using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Events.Scoring;
using Wayd.Common.Domain.Scoring;
using Wayd.Infrastructure.IntegrationTests.Infrastructure;
using Wayd.Infrastructure.Migrators.MSSQL.Migrations;
using Wayd.Infrastructure.Persistence.Activities;

namespace Wayd.Infrastructure.IntegrationTests.Sut.Persistence;

/// <summary>
/// Proves each baseline the Backfill-Scoring-Model-Family-Baseline-Activity migration writes is the entry
/// <see cref="ActivityLogEntryFactory"/> builds for the same baseline event.
/// </summary>
/// <remarks>
/// The payloads are hand-built T-SQL, so only a real SQL Server shows they read back the way the serializer writes
/// them.
/// </remarks>
[Collection(nameof(SqlServerTestCollection))]
public sealed class ScoringModelFamilyBaselineBackfillTests(SqlServerDbContextFixture fixture)
{
    private static readonly Instant Now = Instant.FromUtc(2026, 1, 15, 9, 30, 0);

    private readonly SqlServerDbContextFixture _fixture = fixture;

    [Theory]
    [InlineData("Weighted \"shortest\" job first.\nRanks by cost of delay.", false)]
    [InlineData("Retired.", true)]
    public async Task Backfill_WritesTheBaselineTheFactoryWould(string description, bool archived)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var family = await SeedFamily(ct, description, archived);

        // Act
        await RunBackfill(ct);

        // Assert
        await AssertBaseline(family.Id, ct);
    }

    [Fact]
    public async Task Backfill_RunTwice_WritesOneBaseline()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var family = await SeedFamily(ct, "Twice.", archived: false);
        await RunBackfill(ct);

        // Act
        await RunBackfill(ct);

        // Assert
        await using var verify = _fixture.CreateContext();
        (await verify.ActivityLogs.CountAsync(a => a.AggregateId == family.Id, ct)).Should().Be(1);
    }

    [Fact]
    public async Task Backfill_AFamilyWithACreationEntry_IsLeftAsItIs()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var family = NewFamily("Created after the migration.");
        await using (var context = _fixture.CreateContext())
        {
            context.ScoringModelFamilies.Add(family);
            await context.SaveChangesAsync(ct);
        }

        // Act
        await RunBackfill(ct);

        // Assert
        await using var verify = _fixture.CreateContext();
        var entry = await verify.ActivityLogs.AsNoTracking().SingleAsync(a => a.AggregateId == family.Id, ct);
        entry.EventType.Should().Be(nameof(ScoringModelFamilyCreatedEvent));
    }

    private static ScoringModelFamily NewFamily(string description) => ScoringModelFamily.Create(
        $"Model {Guid.NewGuid():N}", description, EventActor.System, Now,
        criteria: [("Business Value", "BV", null, null, null)],
        outputs: [("Score", "Score", "BV", true)]);

    /// <summary>
    /// Saves a family, then removes the entries its saves wrote for the family itself, leaving it as every family
    /// was when the migration ran: made from a model whose own history stays, with none of its own.
    /// </summary>
    private async Task<ScoringModelFamily> SeedFamily(CancellationToken ct, string description, bool archived)
    {
        var family = NewFamily(description);

        await using var context = _fixture.CreateContext();
        context.ScoringModelFamilies.Add(family);
        await context.SaveChangesAsync(ct);

        if (archived)
        {
            family.ActivateVersion(family.Versions.Single().Id, EventActor.System, Now).IsSuccess.Should().BeTrue();
            family.Archive(EventActor.System, Now).IsSuccess.Should().BeTrue();
            await context.SaveChangesAsync(ct);
        }

        await context.ActivityLogs.Where(a => a.AggregateId == family.Id).ExecuteDeleteAsync(ct);

        return family;
    }

    private async Task RunBackfill(CancellationToken ct)
    {
        // Straight through ADO: the payload's braces would be read as format placeholders by ExecuteSqlRaw.
        await using var context = _fixture.CreateContext();
        var connection = context.Database.GetDbConnection();
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = _20261218144049_BackfillScoringModelFamilyBaselineActivity.UpSql;
        await command.ExecuteNonQueryAsync(ct);
    }

    private async Task AssertBaseline(Guid familyId, CancellationToken ct)
    {
        await using var verify = _fixture.CreateContext();
        var entry = await verify.ActivityLogs.AsNoTracking().SingleAsync(a => a.AggregateId == familyId, ct);
        var family = await verify.ScoringModelFamilies.AsNoTracking()
            .Include(f => f.Versions)
            .SingleAsync(f => f.Id == familyId, ct);
        var recordCreatedOn = await verify.ScoringModelFamilies
            .Where(f => f.Id == familyId)
            .Select(f => EF.Property<Instant>(f, "SystemCreated"))
            .SingleAsync(ct);

        var expectedEvent = new ScoringModelFamilyBaselinedEvent(family.Id, family.Key, family.Name, family.Description,
            family.State, family.Versions.Single(v => v.Version == 1).Id, recordCreatedOn, null, entry.Timestamp);
        var expected = ActivityLogEntryFactory.CreateActivityLogEntry(expectedEvent, family, 0, null);

        entry.EventId.Should().Be(expectedEvent.EventId);
        entry.Should().BeEquivalentTo(expected, options => options
            .Including(e => e.EventType)
            .Including(e => e.Category)
            .Including(e => e.EventVersion)
            .Including(e => e.DomainArea)
            .Including(e => e.AggregateType)
            .Including(e => e.AggregateId)
            .Including(e => e.ActorKind)
            .Including(e => e.UserId)
            .Including(e => e.EmployeeId)
            .Including(e => e.Ordinal)
            .Including(e => e.CorrelationId)
            .Including(e => e.Summary));
        JsonNode.DeepEquals(JsonNode.Parse(entry.Payload), JsonNode.Parse(expected.Payload))
            .Should().BeTrue($"the backfilled payload {entry.Payload} should match the serialized event {expected.Payload}");
    }
}
