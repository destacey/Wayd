using AwesomeAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.Requests.WorkManagement.Commands;
using Wayd.Common.Domain.Enums;
using Wayd.Common.Domain.Enums.AppIntegrations;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Events.WorkManagement.Workspaces;
using Wayd.Common.Domain.Models;
using Wayd.Tests.Shared;
using Wayd.Work.Application.Tests.Infrastructure;
using Wayd.Work.Application.Workspaces.Commands;
using Wayd.Work.Domain.Models;
using Wayd.Work.Domain.Tests.Data;
using Xunit;

namespace Wayd.Work.Application.Tests.Sut.Workspaces.Commands;

public sealed class AdoptExternalWorkspaceCommandHandlerTests : IDisposable
{
    private const string SystemId = "org-1";
    private const string ProjectId = "6f1c2a4e-0b7d-4e38-9a51-2d8c3f7e6b90";

    private readonly FakeWorkDbContext _workDbContext = new();
    private readonly TestingDateTimeProvider _clock = new(new DateTime(2026, 12, 6, 12, 0, 0));
    private readonly AdoptExternalWorkspaceCommandHandler _handler;

    public AdoptExternalWorkspaceCommandHandlerTests()
    {
        var currentUser = new Mock<ICurrentUser>();
        currentUser.Setup(u => u.GetUserId()).Returns("user-1");

        _handler = new AdoptExternalWorkspaceCommandHandler(_workDbContext, currentUser.Object, _clock, Mock.Of<ILogger<AdoptExternalWorkspaceCommandHandler>>());
    }

    public void Dispose() => _workDbContext.Dispose();

    private Workspace CreateReleasedWorkspace()
    {
        var workspace = new WorkspaceFaker()
            .WithOwnershipInfo(OwnershipInfo.CreateExternalOwned(Connector.AzureDevOps, SystemId, ProjectId))
            .Generate();
        workspace.Release(EventActor.System, _clock.Now);
        workspace.ClearDomainEvents();
        return workspace;
    }

    [Fact]
    public async Task Handle_WhenTheWorkspaceWasReleasedFromTheProject_AdoptsItAndSaves()
    {
        // Arrange
        var workspace = CreateReleasedWorkspace();
        _workDbContext.AddWorkspace(workspace);

        // Act
        var result = await _handler.Handle(new AdoptExternalWorkspaceCommand(workspace.Id, Connector.AzureDevOps, SystemId, ProjectId), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        workspace.OwnershipInfo.Ownership.Should().Be(Ownership.Managed);
        workspace.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<WorkspaceAdoptedEvent>()
            .Which.Actor.UserId.Should().Be("user-1");
        _workDbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_WhenTheWorkspaceWasReleasedFromAnotherProject_ReturnsFailure_AndDoesNotSave()
    {
        // Arrange
        var workspace = CreateReleasedWorkspace();
        _workDbContext.AddWorkspace(workspace);

        // Act
        var result = await _handler.Handle(new AdoptExternalWorkspaceCommand(workspace.Id, Connector.AzureDevOps, SystemId, Guid.NewGuid().ToString()), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        workspace.OwnershipInfo.Ownership.Should().Be(Ownership.Owned);
        _workDbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_WhenTheWorkspaceIsNotFound_ReturnsFailure()
    {
        // Arrange
        var command = new AdoptExternalWorkspaceCommand(Guid.NewGuid(), Connector.AzureDevOps, SystemId, ProjectId);

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        _workDbContext.SaveChangesCallCount.Should().Be(0);
    }
}
