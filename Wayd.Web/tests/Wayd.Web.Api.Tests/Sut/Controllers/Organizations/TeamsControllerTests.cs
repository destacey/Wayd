using System.Reflection;
using AwesomeAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Moq.AutoMock;
using NodaTime;
using Wayd.Common.Application.Dtos;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Domain.Authorization;
using Wayd.Infrastructure.Auth.Permissions;
using Wayd.Organization.Application.Models;
using Wayd.Organization.Application.Teams.Queries;
using Wayd.Web.Api.Controllers.Organizations;
using Wayd.Work.Application.Iterations.Dtos;
using Wayd.Work.Application.Iterations.Queries;
using Wayd.Work.Application.WorkItems.Dtos;
using Wayd.Work.Application.WorkItems.Queries;
using Wayd.Work.Application.WorkTeams.Dtos;
using Wayd.Work.Domain.Models;

namespace Wayd.Web.Api.Tests.Sut.Controllers.Organizations;

public sealed class TeamsControllerTests
{
    private readonly AutoMocker _mocker = new();

    private TeamsController CreateController()
    {
        var controller = _mocker.CreateInstance<TeamsController>();
        controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };
        return controller;
    }

    [Fact]
    public async Task GetTeamBacklogCount_ReturnsTheCountForTheTeam()
    {
        // Arrange
        var teamId = Guid.NewGuid();
        var expected = new WorkItemCountDto(37);
        GetTeamBacklogCountQuery? sent = null;
        _mocker
            .GetMock<IDispatcher>()
            .Setup(d => d.Send(It.IsAny<GetTeamBacklogCountQuery>(), It.IsAny<CancellationToken>()))
            .Callback((IQuery<WorkItemCountDto> query, CancellationToken _) => sent = (GetTeamBacklogCountQuery)query)
            .ReturnsAsync(expected);

        var controller = CreateController();

        // Act
        var result = await controller.GetTeamBacklogCount(teamId.ToString(), TestContext.Current.CancellationToken);

        // Assert
        result.Result.Should().BeOfType<OkObjectResult>().Which.Value.Should().Be(expected);
        var filter = sent!.TeamFilter.Compile();
        filter(WorkItemOf(teamId)).Should().BeTrue();
        filter(WorkItemOf(Guid.NewGuid())).Should().BeFalse();
    }

    /// <summary>A work item with only its team set, which is all a team filter by id reads.</summary>
    private static WorkItem WorkItemOf(Guid teamId)
    {
        var item = (WorkItem)Activator.CreateInstance(typeof(WorkItem), nonPublic: true)!;
        typeof(WorkItem).GetProperty(nameof(WorkItem.TeamId))!.SetValue(item, teamId);
        return item;
    }

    [Fact]
    public async Task GetActiveSprint_WhenTheTeamHasOne_ReturnsIt()
    {
        // Arrange
        var teamId = Guid.NewGuid();
        var sprint = new SprintDetailsDto
        {
            Id = Guid.NewGuid(),
            Key = 12,
            Name = "Sprint 12",
            State = new SimpleNavigationDto { Id = 2, Name = "Active" },
            Start = new LocalDate(2026, 10, 12),
            End = new LocalDate(2026, 10, 25),
            Team = new WorkTeamNavigationDto { Id = teamId, Key = 3, Name = "Team Atlas", Code = "ATLAS", Type = "Team" },
        };
        _mocker
            .GetMock<IDispatcher>()
            .Setup(d => d.Send(It.Is<GetTeamActiveSprintQuery>(q => q.TeamId == teamId), It.IsAny<CancellationToken>()))
            .ReturnsAsync(sprint);

        var controller = CreateController();

        // Act
        var result = await controller.GetActiveSprint(teamId, TestContext.Current.CancellationToken);

        // Assert
        result.Result.Should().BeOfType<OkObjectResult>()
            .Which.Value.Should().BeSameAs(sprint);
    }

    [Fact]
    public async Task GetActiveSprint_WhenTheTeamHasNoSprintInProgress_ReturnsNotFound()
    {
        // Arrange — a null answer must not become an empty 204, which a hosted MCP tool reports as a failure.
        _mocker
            .GetMock<IDispatcher>()
            .Setup(d => d.Send(It.IsAny<GetTeamActiveSprintQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((SprintDetailsDto?)null);

        var controller = CreateController();

        // Act
        var result = await controller.GetActiveSprint(Guid.NewGuid(), TestContext.Current.CancellationToken);

        // Assert
        result.Result.Should().BeOfType<NotFoundResult>();
    }

    [Fact]
    public async Task GetTeamMemberships_ForATeamWithNone_ReturnsAnEmptyList()
    {
        // Arrange
        var teamId = Guid.NewGuid();
        _mocker
            .GetMock<IDispatcher>()
            .Setup(d => d.Send(It.Is<GetTeamMembershipsQuery>(q => q.TeamId == teamId), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<TeamMembershipDto>());

        var controller = CreateController();

        // Act
        var result = await controller.GetTeamMemberships(teamId, TestContext.Current.CancellationToken);

        // Assert
        result.Result.Should().BeOfType<OkObjectResult>()
            .Which.Value.Should().BeAssignableTo<IEnumerable<TeamMembershipDto>>()
            .Which.Should().BeEmpty();
    }

    [Fact]
    public async Task GetTeamMemberships_ForAnUnknownTeam_ReturnsNotFound()
    {
        // Arrange
        _mocker
            .GetMock<IDispatcher>()
            .Setup(d => d.Send(It.IsAny<GetTeamMembershipsQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<TeamMembershipDto>?)null);

        var controller = CreateController();

        // Act
        var result = await controller.GetTeamMemberships(Guid.NewGuid(), TestContext.Current.CancellationToken);

        // Assert
        result.Result.Should().BeOfType<NotFoundResult>();
    }

    [Theory]
    [InlineData(nameof(TeamsController.AddTeamMembership))]
    [InlineData(nameof(TeamsController.UpdateTeamMembership))]
    [InlineData(nameof(TeamsController.RemoveTeamMembership))]
    public void TeamMembershipEndpoints_RequireTheManageTeamMembershipsPermission(string method)
    {
        // Arrange — the UI and the team hierarchy import gate a team's place in the hierarchy on this permission
        var expected = ApplicationPermission.NameFor(ApplicationAction.ManageTeamMemberships, ApplicationResource.Teams);

        // Act
        var policy = typeof(TeamsController)
            .GetMethod(method)!
            .GetCustomAttribute<MustHavePermissionAttribute>()!
            .Policy;

        // Assert
        policy.Should().Be(expected);
    }

    [Theory]
    [InlineData(nameof(TeamsController.AddMember))]
    [InlineData(nameof(TeamsController.UpdateMember))]
    [InlineData(nameof(TeamsController.RemoveMember))]
    [InlineData(nameof(TeamsController.ImportMembers))]
    public void TeamMemberEndpoints_RequireTheUpdateTeamsPermission(string method)
    {
        // Arrange
        var expected = ApplicationPermission.NameFor(ApplicationAction.Update, ApplicationResource.Teams);

        // Act
        var policy = typeof(TeamsController)
            .GetMethod(method)!
            .GetCustomAttribute<MustHavePermissionAttribute>()!
            .Policy;

        // Assert
        policy.Should().Be(expected);
    }
}
