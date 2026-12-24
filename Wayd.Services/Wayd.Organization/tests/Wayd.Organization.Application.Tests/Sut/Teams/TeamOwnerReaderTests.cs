using AwesomeAssertions;
using NodaTime;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Tests.Data;
using Wayd.Organization.Application.Tests.Infrastructure;
using Wayd.Organization.Domain.Models;
using Wayd.Organization.Domain.Tests.Data;

namespace Wayd.Organization.Application.Tests.Sut.Teams;

public sealed class TeamOwnerReaderTests : IDisposable
{
    private static readonly LocalDate _start = BusinessTree.Start;
    private static readonly LocalDate _july = new(2026, 7, 1);

    private readonly FakeOrganizationDbContext _dbContext = new();
    private readonly TeamOwnerTestHarness _owners;

    public TeamOwnerReaderTests() => _owners = new(_dbContext);

    public void Dispose() => _dbContext.Dispose();

    [Fact]
    public async Task OwnersOn_NamesTheTeamAnOwnerIsInheritedFrom_AndTheRootWhenNoneIsSet()
    {
        // Arrange
        var parent = new TeamOfTeamsFaker(_start).Generate();
        var child = new TeamFaker(_start).Generate();
        var alone = new TeamFaker(_start).Generate();
        _dbContext.AddTeamOfTeams(parent);
        _dbContext.AddTeams([child, alone]);
        child.AddTeamMembership(parent, new MembershipDateRange(_start, null), EventActor.System, BusinessTree.Now).IsSuccess.Should().BeTrue();
        _owners.SetOwner(parent.Id, _owners.Emea, _start);

        // Act
        var owners = await _owners.Reader.OwnersOn([parent.Id, child.Id, alone.Id], _july, TestContext.Current.CancellationToken);

        // Assert
        owners.Should().HaveCount(3);
        owners[parent.Id].Should().Match<Application.Teams.Dtos.TeamOwnerDto>(o => o.Organization.Code == "EMEA" && o.IsSet && o.InheritedFrom == null);
        owners[child.Id].Should().Match<Application.Teams.Dtos.TeamOwnerDto>(o => o.Organization.Code == "EMEA" && o.IsSet && o.InheritedFrom!.Id == parent.Id);
        owners[alone.Id].Should().Match<Application.Teams.Dtos.TeamOwnerDto>(o => o.Organization.Code == "COMPANY" && !o.IsSet && o.InheritedFrom == null);
    }

    [Fact]
    public async Task OwnerOn_IsTheOwnerOfThatDay()
    {
        // Arrange — owned from July, so by the root before
        var team = new TeamFaker(_start).Generate();
        _dbContext.AddTeam(team);
        _owners.SetOwner(team.Id, _owners.Apac, _july);

        // Act
        var before = await _owners.Reader.OwnerOn(team.Id, _july.PlusDays(-1), TestContext.Current.CancellationToken);
        var after = await _owners.Reader.OwnerOn(team.Id, _july, TestContext.Current.CancellationToken);

        // Assert
        before!.Organization.Code.Should().Be("COMPANY");
        before.IsSet.Should().BeFalse();
        after!.Organization.Code.Should().Be("APAC");
        after.IsSet.Should().BeTrue();
    }

    [Fact]
    public async Task OwnersOn_IsEmpty_WhileTheFeatureIsOff()
    {
        // Arrange
        var team = new TeamFaker(_start).Generate();
        _dbContext.AddTeam(team);
        _owners.SetOwner(team.Id, _owners.Emea, _start);
        _owners.SetFeature(false);

        // Act
        var owners = await _owners.Reader.OwnersOn([team.Id], _july, TestContext.Current.CancellationToken);

        // Assert
        owners.Should().BeEmpty();
    }
}
