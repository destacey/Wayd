using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using CSharpFunctionalExtensions;
using Wayd.Work.Application.WorkItems.Dtos;
using Wayd.Work.Application.WorkItems.Queries;
using Wayd.Work.Domain.Models;
using Wayd.Work.IntegrationTests.Infrastructure;

namespace Wayd.Work.IntegrationTests.Sut;

/// <summary>
/// Runs against real SQL Server because the rich text is projected through the optional extended row, a
/// navigation SQL Server must left-join, which an in-memory fake would not translate.
/// </summary>
[Collection(SqlServerTestCollection.Name)]
public sealed class GetWorkItemQueryHandlerTests(SqlServerDbContextFixture fixture)
{
    private const string SystemId = "get-work-item-test";

    private readonly SqlServerDbContextFixture _fixture = fixture;

    [Fact]
    public async Task Handle_ReturnsEachRichTextField_FromTheExtendedRow()
    {
        // Arrange - distinct values, so a field mapped from the wrong column shows
        var ct = TestContext.Current.CancellationToken;
        await _fixture.ResetWorkData(ct);
        MapsterConfiguration.Ensure();
        var workspaceId = await WorkItemHistorySeeder.SeedWorkspace(_fixture, SystemId, "HIST", ct);
        var workItemId = await WorkItemHistorySeeder.SeedWorkItem(_fixture, workspaceId, 101, ct);
        await using (var seed = _fixture.CreateContext())
        {
            await seed.Database.ExecuteSqlInterpolatedAsync(
                $"""
                INSERT INTO [Work].[WorkItemsExtended] ([Id], [Description], [AcceptanceCriteria], [ReproSteps])
                VALUES ({workItemId}, 'The description', 'The criteria', 'The steps');
                """,
                ct);
        }

        // Act
        var result = await Get(workspaceId, 101, ct);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.Description.Should().Be("The description");
        result.Value.AcceptanceCriteria.Should().Be("The criteria");
        result.Value.ReproSteps.Should().Be("The steps");
    }

    [Fact]
    public async Task Handle_WithNoExtendedRow_ReturnsTheItemWithoutRichText()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await _fixture.ResetWorkData(ct);
        MapsterConfiguration.Ensure();
        var workspaceId = await WorkItemHistorySeeder.SeedWorkspace(_fixture, SystemId, "HIST", ct);
        await WorkItemHistorySeeder.SeedWorkItem(_fixture, workspaceId, 102, ct);

        // Act
        var result = await Get(workspaceId, 102, ct);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull("an item without an extended row is still returned");
        result.Value!.Description.Should().BeNull();
        result.Value.AcceptanceCriteria.Should().BeNull();
        result.Value.ReproSteps.Should().BeNull();
    }

    private async Task<Result<WorkItemDetailsDto?>> Get(Guid workspaceId, int externalId, CancellationToken ct)
    {
        await using var accessor = new WaydDbContextAccessor(_fixture);
        var handler = new GetWorkItemQueryHandler(accessor.Context, NullLogger<GetWorkItemQueryHandler>.Instance);
        return await handler.Handle(new GetWorkItemQuery(workspaceId, new WorkItemKey($"HIST-{externalId}")), ct);
    }
}
