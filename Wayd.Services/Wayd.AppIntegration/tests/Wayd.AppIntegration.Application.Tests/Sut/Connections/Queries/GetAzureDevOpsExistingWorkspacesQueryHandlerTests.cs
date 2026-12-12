using AwesomeAssertions;
using Moq;
using NodaTime;
using Wayd.AppIntegration.Application.Connections.Dtos.AzureDevOps;
using Wayd.AppIntegration.Application.Connections.Queries.AzureDevOps;
using Wayd.AppIntegration.Application.Tests.Infrastructure;
using Wayd.AppIntegration.Domain.Models;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.Requests.WorkManagement.Queries;
using Wayd.Common.Domain.Enums;
using Wayd.Common.Domain.Enums.AppIntegrations;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Models;

namespace Wayd.AppIntegration.Application.Tests.Sut.Connections.Queries;

public class GetAzureDevOpsExistingWorkspacesQueryHandlerTests : IDisposable
{
    private static readonly Instant _now = Instant.FromUtc(2026, 12, 5, 12, 0, 0);

    private readonly FakeAppIntegrationDbContext _db = new();
    private readonly Mock<IDispatcher> _dispatcher = new();
    private readonly GetAzureDevOpsExistingWorkspacesQueryHandler _sut;

    public GetAzureDevOpsExistingWorkspacesQueryHandlerTests()
    {
        _sut = new GetAzureDevOpsExistingWorkspacesQueryHandler(_db, _dispatcher.Object);
    }

    public void Dispose() => _db.Dispose();

    private AzureDevOpsBoardsConnection AddConnection(string name, string? systemId, IEnumerable<(Guid ProjectId, Guid? WorkspaceId)> projects, bool isDeleted = false)
    {
        var workspaces = projects.Select(p =>
        {
            var workspace = AzureDevOpsBoardsWorkspace.Create(p.ProjectId, $"Project {p.ProjectId}", null, Guid.CreateVersion7());
            if (p.WorkspaceId is not null)
                workspace.AddIntegrationState(IntegrationState<Guid>.Create(p.WorkspaceId.Value, true));
            return workspace;
        }).ToList();

        var connection = AzureDevOpsBoardsConnection.Create(name, null, systemId,
            new AzureDevOpsBoardsConnectionConfiguration("TestOrg", "TestPAT", workspaces: workspaces), true, null, EventActor.System, _now);
        connection.IsDeleted = isDeleted;

        _db.AddAzureDevOpsBoardsConnection(connection);
        return connection;
    }

    private void SetupWorkspaces(params ExternalWorkspaceDto[] workspaces)
    {
        _dispatcher
            .Setup(d => d.Send(It.IsAny<GetExternalWorkspacesQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(workspaces);
    }

    private static ExternalWorkspaceDto Workspace(Guid id, Guid projectId, string key, Ownership ownership = Ownership.Managed) =>
        new(id, key, $"Workspace {key}", projectId.ToString(), "system-id", ownership, Guid.CreateVersion7(), true);

    [Fact]
    public async Task Handle_ListsTheProjectsNotSetUpThatHaveAWorkspace_WithTheirHolder()
    {
        // Arrange
        var heldByLive = (ProjectId: Guid.CreateVersion7(), WorkspaceId: Guid.CreateVersion7());
        var heldByDeleted = (ProjectId: Guid.CreateVersion7(), WorkspaceId: Guid.CreateVersion7());
        var released = (ProjectId: Guid.CreateVersion7(), WorkspaceId: Guid.CreateVersion7());
        var setUpHere = (ProjectId: Guid.CreateVersion7(), WorkspaceId: Guid.CreateVersion7());
        var notInWayd = Guid.CreateVersion7();

        var connection = AddConnection("New", "system-id",
            [(heldByLive.ProjectId, null), (heldByDeleted.ProjectId, null), (released.ProjectId, null), (setUpHere.ProjectId, setUpHere.WorkspaceId), (notInWayd, null)]);
        var live = AddConnection("Old", "system-id", [(heldByLive.ProjectId, heldByLive.WorkspaceId)]);
        var deleted = AddConnection("Older", "system-id", [(heldByDeleted.ProjectId, heldByDeleted.WorkspaceId), (heldByLive.ProjectId, heldByLive.WorkspaceId)], isDeleted: true);

        SetupWorkspaces(
            Workspace(heldByLive.WorkspaceId, heldByLive.ProjectId, "AAA"),
            Workspace(heldByDeleted.WorkspaceId, heldByDeleted.ProjectId, "BBB"),
            Workspace(released.WorkspaceId, released.ProjectId, "CCC", Ownership.Owned));

        // Act
        var result = await _sut.Handle(new GetAzureDevOpsExistingWorkspacesQuery(connection.Id), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Select(w => w.WorkspaceKey).Should().Equal("AAA", "BBB", "CCC");

        var first = result.Value[0];
        first.WorkspaceExternalId.Should().Be(heldByLive.ProjectId);
        first.WorkspaceId.Should().Be(heldByLive.WorkspaceId);
        first.Ownership.Should().Be(Ownership.Managed);
        first.HeldBy.Should().Be(new AzureDevOpsWorkspaceHolderDto(live.Id, "Old", false));

        result.Value[1].HeldBy.Should().Be(new AzureDevOpsWorkspaceHolderDto(deleted.Id, "Older", true));
        result.Value[2].HeldBy.Should().BeNull();
        result.Value[2].Ownership.Should().Be(Ownership.Owned);

        _dispatcher.Verify(d => d.Send(It.Is<GetExternalWorkspacesQuery>(q =>
            q.Connector == Connector.AzureDevOps
            && q.SystemId == "system-id"
            && q.ExternalIds.Count == 4
            && !q.ExternalIds.Contains(setUpHere.ProjectId.ToString())), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenTheConnectionHasNoSystemId_ReturnsNothing()
    {
        // Arrange
        var connection = AddConnection("New", null, [(Guid.CreateVersion7(), null)]);

        // Act
        var result = await _sut.Handle(new GetAzureDevOpsExistingWorkspacesQuery(connection.Id), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeEmpty();
        _dispatcher.Verify(d => d.Send(It.IsAny<GetExternalWorkspacesQuery>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenTheConnectionIsDeleted_ReturnsFailure()
    {
        // Arrange
        var connection = AddConnection("New", "system-id", [], isDeleted: true);

        // Act
        var result = await _sut.Handle(new GetAzureDevOpsExistingWorkspacesQuery(connection.Id), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
    }
}
