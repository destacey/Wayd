using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using Wayd.AppIntegration.Application.Connections.Commands.AzureDevOps;
using Wayd.AppIntegration.Application.Tests.Infrastructure;
using Wayd.AppIntegration.Domain.Models;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Events.AppIntegration;
using Wayd.Common.Domain.Models;
using Wayd.Tests.Shared;

namespace Wayd.AppIntegration.Application.Tests.Sut.Connections.Commands.AzureDevOps;

public class TakeOverAzureDevOpsWorkspaceCommandHandlerTests : IDisposable
{
    private readonly FakeAppIntegrationDbContext _db = new();
    private readonly TestingDateTimeProvider _clock = new(new DateTime(2026, 12, 5, 12, 0, 0));
    private readonly TakeOverAzureDevOpsWorkspaceCommandHandler _sut;

    public TakeOverAzureDevOpsWorkspaceCommandHandlerTests()
    {
        var currentUser = new Mock<ICurrentUser>();
        currentUser.Setup(u => u.GetUserId()).Returns(Guid.NewGuid().ToString());

        _sut = new TakeOverAzureDevOpsWorkspaceCommandHandler(_db, currentUser.Object, _clock, Mock.Of<ILogger<TakeOverAzureDevOpsWorkspaceCommandHandler>>());
    }

    public void Dispose() => _db.Dispose();

    private AzureDevOpsBoardsConnection AddConnection(string name, Guid projectId, Guid? heldWorkspaceId = null, bool isDeleted = false)
    {
        var project = AzureDevOpsBoardsWorkspace.Create(projectId, "Project", null, Guid.CreateVersion7());
        if (heldWorkspaceId is not null)
            project.AddIntegrationState(IntegrationState<Guid>.Create(heldWorkspaceId.Value, true));

        var connection = AzureDevOpsBoardsConnection.Create(name, null, "system-id",
            new AzureDevOpsBoardsConnectionConfiguration("TestOrg", "TestPAT", workspaces: [project]), true, null, EventActor.System, _clock.Now);
        connection.IsDeleted = isDeleted;

        _db.AddAzureDevOpsBoardsConnection(connection);
        return connection;
    }

    [Fact]
    public async Task Handle_TakesTheWorkspaceFromLiveAndDeletedHoldersInOneSave()
    {
        // Arrange
        var projectId = Guid.CreateVersion7();
        var workspaceId = Guid.CreateVersion7();
        var taker = AddConnection("New", projectId);
        var liveHolder = AddConnection("Old", projectId, workspaceId);
        var deletedHolder = AddConnection("Older", projectId, workspaceId, isDeleted: true);
        var bystander = AddConnection("Other", projectId, Guid.CreateVersion7());

        // Act
        var result = await _sut.Handle(new TakeOverAzureDevOpsWorkspaceCommand(taker.Id, projectId, workspaceId, "DATA"), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        _db.SaveChangesCallCount.Should().Be(1);

        taker.Configuration.Workspaces.Single().IntegrationState!.InternalId.Should().Be(workspaceId);
        liveHolder.Configuration.Workspaces.Single().HasIntegration.Should().BeFalse();
        deletedHolder.Configuration.Workspaces.Single().HasIntegration.Should().BeFalse();
        bystander.Configuration.Workspaces.Single().HasIntegration.Should().BeTrue();

        taker.DomainEvents.OfType<ConnectionWorkspaceTakenOverEvent>().Single()
            .FromConnectionIds.Should().BeEquivalentTo([liveHolder.Id, deletedHolder.Id]);
    }

    [Fact]
    public async Task Handle_WhenAHolderChangedConcurrently_ReturnsARetryableFailure()
    {
        // Arrange
        var projectId = Guid.CreateVersion7();
        var workspaceId = Guid.CreateVersion7();
        var taker = AddConnection("New", projectId);
        AddConnection("Old", projectId, workspaceId);
        _db.SaveChangesException = new DbUpdateConcurrencyException("The row version changed.");

        // Act
        var result = await _sut.Handle(new TakeOverAzureDevOpsWorkspaceCommand(taker.Id, projectId, workspaceId, "DATA"), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(TakeOverAzureDevOpsWorkspaceCommandHandler.ConcurrentChangeError);
    }

    [Fact]
    public async Task Handle_WhenTheConnectionIsDeleted_ReturnsFailure()
    {
        // Arrange
        var projectId = Guid.CreateVersion7();
        var taker = AddConnection("New", projectId, isDeleted: true);

        // Act
        var result = await _sut.Handle(new TakeOverAzureDevOpsWorkspaceCommand(taker.Id, projectId, Guid.CreateVersion7(), "DATA"), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        _db.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_WhenTheTakeOverIsRefused_SavesNothing()
    {
        // Arrange
        var projectId = Guid.CreateVersion7();
        var workspaceId = Guid.CreateVersion7();
        var taker = AddConnection("New", projectId, workspaceId);

        // Act
        var result = await _sut.Handle(new TakeOverAzureDevOpsWorkspaceCommand(taker.Id, projectId, workspaceId, "DATA"), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("already set up");
        _db.SaveChangesCallCount.Should().Be(0);
    }
}
