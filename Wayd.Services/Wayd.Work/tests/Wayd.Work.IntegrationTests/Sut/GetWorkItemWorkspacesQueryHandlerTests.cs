using Microsoft.EntityFrameworkCore;
using Wayd.Common.Application.Requests.WorkManagement.Queries;
using Wayd.Work.Application.WorkItems.Queries;
using Wayd.Work.IntegrationTests.Infrastructure;

namespace Wayd.Work.IntegrationTests.Sut;

/// <summary>
/// Runs against real SQL Server because the query filters on the workspace's ownership through a
/// navigation, which an in-memory fake would not follow.
/// </summary>
[Collection(SqlServerTestCollection.Name)]
public sealed class GetWorkItemWorkspacesQueryHandlerTests(SqlServerDbContextFixture fixture)
{
    private const string SystemId = "holders-test";

    private readonly SqlServerDbContextFixture _fixture = fixture;

    [Fact]
    public async Task Handle_ReturnsTheWorkspaceHoldingEachItem_AmongTheWorkspacesGiven()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await _fixture.ResetWorkData(ct);
        var workspaceId = await WorkItemHistorySeeder.SeedWorkspace(_fixture, SystemId, "HOLD", ct);
        var siblingId = await WorkItemHistorySeeder.SeedSiblingWorkspace(_fixture, workspaceId, "HOLD2", ct);
        var otherConnectionsId = await WorkItemHistorySeeder.SeedSiblingWorkspace(_fixture, workspaceId, "OTHER", ct);
        await WorkItemHistorySeeder.SeedWorkItem(_fixture, workspaceId, 101, ct);
        await WorkItemHistorySeeder.SeedWorkItem(_fixture, siblingId, 102, ct);
        await WorkItemHistorySeeder.SeedWorkItem(_fixture, otherConnectionsId, 103, ct);

        await using var accessor = new WaydDbContextAccessor(_fixture);
        var handler = new GetWorkItemWorkspacesQueryHandler(accessor.Context);

        // Act
        var result = await handler.Handle(new GetWorkItemWorkspacesQuery([workspaceId, siblingId], [101, 102, 103, 104]), ct);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeEquivalentTo(new Dictionary<int, Guid>
        {
            [101] = workspaceId,
            [102] = siblingId,
        }, "103 is held by a workspace not asked about, such as another connection's, and 104 is held nowhere");
    }

    [Fact]
    public async Task Handle_LeavesOutItemsOfAReleasedWorkspace()
    {
        // Arrange - a released workspace keeps its system id and its items' ids, but no sync writes to it
        var ct = TestContext.Current.CancellationToken;
        await _fixture.ResetWorkData(ct);
        var workspaceId = await WorkItemHistorySeeder.SeedWorkspace(_fixture, SystemId, "HOLD", ct);
        var releasedId = await WorkItemHistorySeeder.SeedSiblingWorkspace(_fixture, workspaceId, "GONE", ct);
        await WorkItemHistorySeeder.SeedWorkItem(_fixture, workspaceId, 101, ct);
        await WorkItemHistorySeeder.SeedWorkItem(_fixture, releasedId, 102, ct);
        await using (var context = _fixture.CreateContext())
        {
            // As the seeder writes workspaces: its rows carry no external reference for the domain to release.
            await context.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE [Work].[Workspaces] SET [Ownership] = 'Owned' WHERE [Id] = {releasedId};", ct);
        }

        await using var accessor = new WaydDbContextAccessor(_fixture);
        var handler = new GetWorkItemWorkspacesQueryHandler(accessor.Context);

        // Act
        var result = await handler.Handle(new GetWorkItemWorkspacesQuery([workspaceId, releasedId], [101, 102]), ct);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeEquivalentTo(new Dictionary<int, Guid> { [101] = workspaceId });
    }
}
