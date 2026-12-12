using AwesomeAssertions;
using Wayd.Common.Application.Requests.WorkManagement.Queries;
using Wayd.Common.Domain.Enums;
using Wayd.Common.Domain.Enums.AppIntegrations;
using Wayd.Common.Domain.Models;
using Wayd.Work.Application.Tests.Infrastructure;
using Wayd.Work.Application.Workspaces.Queries;
using Wayd.Work.Domain.Tests.Data;
using Xunit;

namespace Wayd.Work.Application.Tests.Sut.Workspaces.Queries;

public sealed class GetExternalWorkspacesQueryHandlerTests : IDisposable
{
    private const string SystemId = "org-1";

    private readonly FakeWorkDbContext _fakeWorkDbContext = new();
    private readonly GetExternalWorkspacesQueryHandler _handler;

    public GetExternalWorkspacesQueryHandlerTests()
    {
        _handler = new GetExternalWorkspacesQueryHandler(_fakeWorkDbContext);
    }

    public void Dispose()
    {
        _fakeWorkDbContext.Dispose();
    }

    [Fact]
    public async Task Handle_MatchesOnTheFullReference()
    {
        // Arrange
        var projectId = Guid.NewGuid().ToString();
        var match = new WorkspaceFaker().AsExternal(Connector.AzureDevOps, SystemId, projectId).Generate();
        var otherSystem = new WorkspaceFaker().AsExternal(Connector.AzureDevOps, "org-2", projectId).Generate();
        var otherProject = new WorkspaceFaker().AsExternal(Connector.AzureDevOps, SystemId, Guid.NewGuid().ToString()).Generate();
        _fakeWorkDbContext.AddWorkspaces([match, otherSystem, otherProject]);

        // Act
        var result = await _handler.Handle(new GetExternalWorkspacesQuery(Connector.AzureDevOps, SystemId, [projectId]), TestContext.Current.CancellationToken);

        // Assert
        var found = result.Should().ContainSingle().Subject;
        found.Id.Should().Be(match.Id);
        found.Key.Should().Be(match.Key.Value);
        found.Name.Should().Be(match.Name);
        found.ExternalId.Should().Be(projectId);
        found.SystemId.Should().Be(SystemId);
        found.Ownership.Should().Be(Ownership.Managed);
        found.WorkProcessId.Should().Be(match.WorkProcessId);
    }

    [Fact]
    public async Task Handle_MatchesAWorkspaceWithNoSystemIdRecorded()
    {
        // Arrange
        var projectId = Guid.NewGuid().ToString();
        var workspace = new WorkspaceFaker()
            .WithOwnershipInfo(OwnershipInfo.CreateExternalOwned(Connector.AzureDevOps, null, projectId))
            .Generate();
        _fakeWorkDbContext.AddWorkspace(workspace);

        // Act
        var result = await _handler.Handle(new GetExternalWorkspacesQuery(Connector.AzureDevOps, SystemId, [projectId]), TestContext.Current.CancellationToken);

        // Assert
        result.Should().ContainSingle().Which.SystemId.Should().BeNull();
    }

    [Fact]
    public async Task Handle_ReturnsAReleasedWorkspaceThatKeptItsReference()
    {
        // Arrange
        var projectId = Guid.NewGuid().ToString();
        var released = OwnershipInfo.CreateExternalOwned(Connector.AzureDevOps, SystemId, projectId).Release().Value;
        var workspace = new WorkspaceFaker().WithOwnershipInfo(released).Generate();
        _fakeWorkDbContext.AddWorkspace(workspace);

        // Act
        var result = await _handler.Handle(new GetExternalWorkspacesQuery(Connector.AzureDevOps, SystemId, [projectId]), TestContext.Current.CancellationToken);

        // Assert
        result.Should().ContainSingle().Which.Ownership.Should().Be(Ownership.Owned);
    }

    [Fact]
    public async Task Handle_WhenNoIdsAreAsked_ReturnsNothing()
    {
        // Arrange
        _fakeWorkDbContext.AddWorkspace(new WorkspaceFaker().AsExternal(Connector.AzureDevOps, SystemId).Generate());

        // Act
        var result = await _handler.Handle(new GetExternalWorkspacesQuery(Connector.AzureDevOps, SystemId, []), TestContext.Current.CancellationToken);

        // Assert
        result.Should().BeEmpty();
    }
}
