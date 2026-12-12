using AwesomeAssertions;
using Wayd.AppIntegration.Application.Connections.Queries;
using Wayd.AppIntegration.Application.Tests.Infrastructure;
using Wayd.AppIntegration.Domain.Models;
using Wayd.Common.Application.Requests.AppIntegration;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Models;
using Wayd.Tests.Shared;

namespace Wayd.AppIntegration.Application.Tests.Sut.Connections.Queries;

public sealed class GetWorkspaceSyncHoldersQueryHandlerTests : IDisposable
{
    private readonly FakeAppIntegrationDbContext _db = new();
    private readonly TestingDateTimeProvider _clock = new(new DateTime(2026, 12, 6, 12, 0, 0));
    private readonly GetWorkspaceSyncHoldersQueryHandler _sut;

    public GetWorkspaceSyncHoldersQueryHandlerTests()
    {
        _sut = new GetWorkspaceSyncHoldersQueryHandler(_db);
    }

    public void Dispose() => _db.Dispose();

    private AzureDevOpsBoardsConnection AddConnection(string name, Guid? heldWorkspaceId = null, bool isDeleted = false, bool syncEnabled = true)
    {
        var project = AzureDevOpsBoardsWorkspace.Create(Guid.CreateVersion7(), "Project", null, Guid.CreateVersion7());
        if (heldWorkspaceId is not null)
            project.AddIntegrationState(IntegrationState<Guid>.Create(heldWorkspaceId.Value, syncEnabled));

        var connection = AzureDevOpsBoardsConnection.Create(name, null, "system-id",
            new AzureDevOpsBoardsConnectionConfiguration("TestOrg", "TestPAT", workspaces: [project]), true, null, EventActor.System, _clock.Now);
        connection.IsDeleted = isDeleted;

        _db.AddAzureDevOpsBoardsConnection(connection);
        return connection;
    }

    [Fact]
    public async Task Handle_ReturnsLiveHolders_IncludingPausedOnes_AndSkipsDeletedConnectionsAndOtherWorkspaces()
    {
        // Arrange
        var workspaceId = Guid.CreateVersion7();
        var live = AddConnection("Beta", workspaceId);
        var paused = AddConnection("Alpha", workspaceId, syncEnabled: false);
        AddConnection("Deleted", workspaceId, isDeleted: true);
        AddConnection("Other", Guid.CreateVersion7());
        AddConnection("Unset");

        // Act
        var result = await _sut.Handle(new GetWorkspaceSyncHoldersQuery(workspaceId), TestContext.Current.CancellationToken);

        // Assert
        result.Should().Equal(new WorkspaceSyncHolderDto(paused.Id, "Alpha"), new WorkspaceSyncHolderDto(live.Id, "Beta"));
    }

    [Fact]
    public async Task Handle_WhenNoConnectionHoldsTheWorkspace_ReturnsEmpty()
    {
        // Arrange
        AddConnection("Other", Guid.CreateVersion7());

        // Act
        var result = await _sut.Handle(new GetWorkspaceSyncHoldersQuery(Guid.CreateVersion7()), TestContext.Current.CancellationToken);

        // Assert
        result.Should().BeEmpty();
    }
}
