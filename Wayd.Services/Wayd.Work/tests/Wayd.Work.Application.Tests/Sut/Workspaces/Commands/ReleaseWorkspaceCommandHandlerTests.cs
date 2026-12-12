using AwesomeAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.Requests.AppIntegration;
using Wayd.Common.Domain.Enums;
using Wayd.Common.Domain.Enums.AppIntegrations;
using Wayd.Common.Domain.Events.Planning.Iterations;
using Wayd.Common.Domain.Events.WorkManagement.Workspaces;
using Wayd.Common.Domain.Models;
using Wayd.Tests.Shared;
using Wayd.Work.Application.Iterations;
using Wayd.Work.Application.Tests.Infrastructure;
using Wayd.Work.Application.Workspaces.Commands;
using Wayd.Work.Domain.Models;
using Wayd.Work.Domain.Tests.Data;
using Xunit;

namespace Wayd.Work.Application.Tests.Sut.Workspaces.Commands;

public sealed class ReleaseWorkspaceCommandHandlerTests : IDisposable
{
    private const string SystemId = "org-1";
    private const string ProjectId = "6f1c2a4e-0b7d-4e38-9a51-2d8c3f7e6b90";
    private const string OtherProjectId = "0c5e8b1d-7a24-4f69-b3e0-9d1a6c2f8e47";

    private readonly FakeWorkDbContext _workDbContext = new();
    private readonly Mock<IDispatcher> _dispatcher = new();
    private readonly ReleaseWorkspaceCommandHandler _handler;

    public ReleaseWorkspaceCommandHandlerTests()
    {
        var currentUser = new Mock<ICurrentUser>();
        currentUser.Setup(u => u.GetUserId()).Returns("user-1");

        _dispatcher
            .Setup(d => d.Send(It.IsAny<GetWorkspaceSyncHoldersQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        _handler = new ReleaseWorkspaceCommandHandler(
            _workDbContext,
            _dispatcher.Object,
            currentUser.Object,
            new TestingDateTimeProvider(new DateTime(2026, 12, 6, 12, 0, 0)),
            Mock.Of<ILogger<ReleaseWorkspaceCommandHandler>>());
    }

    public void Dispose() => _workDbContext.Dispose();

    private static Workspace CreateManagedWorkspace() =>
        new WorkspaceFaker()
            .WithOwnershipInfo(OwnershipInfo.CreateExternalOwned(Connector.AzureDevOps, SystemId, ProjectId))
            .Generate();

    private static Iteration CreateManagedIteration(string projectId, int key)
    {
        var iteration = new IterationFaker()
            .WithKey(key)
            .WithOwnershipInfo(OwnershipInfo.CreateExternalOwned(Connector.AzureDevOps, SystemId, Guid.NewGuid().ToString()))
            .Generate();
        iteration.ExternalMetadataManager.Upsert(IterationMetadataNames.ProjectId, projectId);
        return iteration;
    }

    [Fact]
    public async Task Handle_WhenTheWorkspaceIsNotFound_ReturnsFailure()
    {
        // Arrange
        var command = new ReleaseWorkspaceCommand(Guid.NewGuid());

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        _workDbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_WhenWaydOwnsTheWorkspace_ReturnsFailure()
    {
        // Arrange
        var workspace = new WorkspaceFaker().Generate();
        _workDbContext.AddWorkspace(workspace);

        // Act
        var result = await _handler.Handle(new ReleaseWorkspaceCommand(workspace.Id), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        workspace.DomainEvents.Should().BeEmpty();
        _workDbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_WhenAConnectionStillSyncsTheWorkspace_ReturnsFailureNamingIt_AndChangesNothing()
    {
        // Arrange
        var workspace = CreateManagedWorkspace();
        var iteration = CreateManagedIteration(ProjectId, 1);
        _workDbContext.AddWorkspace(workspace);
        _workDbContext.AddIteration(iteration);
        _dispatcher
            .Setup(d => d.Send(It.Is<GetWorkspaceSyncHoldersQuery>(q => q.WorkspaceId == workspace.Id), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new WorkspaceSyncHolderDto(Guid.NewGuid(), "Contoso Boards")]);

        // Act
        var result = await _handler.Handle(new ReleaseWorkspaceCommand(workspace.Id), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("Contoso Boards");
        workspace.OwnershipInfo.Ownership.Should().Be(Ownership.Managed);
        iteration.OwnershipInfo.Ownership.Should().Be(Ownership.Managed);
        _workDbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_WhenNoConnectionHoldsTheWorkspace_ReleasesItAndItsProjectsIterations_InOneSave()
    {
        // Arrange
        var workspace = CreateManagedWorkspace();
        var projectSprint = CreateManagedIteration(ProjectId, 1);
        var otherProjectSprint = CreateManagedIteration(OtherProjectId, 2);
        _workDbContext.AddWorkspace(workspace);
        _workDbContext.AddIterations([projectSprint, otherProjectSprint]);

        // Act
        var result = await _handler.Handle(new ReleaseWorkspaceCommand(workspace.Id), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        workspace.OwnershipInfo.Ownership.Should().Be(Ownership.Owned);
        workspace.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<WorkspaceReleasedEvent>()
            .Which.Actor.UserId.Should().Be("user-1");

        projectSprint.OwnershipInfo.Ownership.Should().Be(Ownership.Owned);
        projectSprint.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<IterationReleasedEvent>();

        otherProjectSprint.OwnershipInfo.Ownership.Should().Be(Ownership.Managed);
        otherProjectSprint.DomainEvents.Should().BeEmpty();

        _workDbContext.SaveChangesCallCount.Should().Be(1);
    }
}
