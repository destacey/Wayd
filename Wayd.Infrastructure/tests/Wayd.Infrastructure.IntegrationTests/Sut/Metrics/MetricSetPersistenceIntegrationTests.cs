using Microsoft.EntityFrameworkCore;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Kpis;
using Wayd.Common.Domain.Metrics;
using Wayd.Infrastructure.IntegrationTests.Infrastructure;

namespace Wayd.Infrastructure.IntegrationTests.Sut.Metrics;

/// <summary>
/// The metric set table against real SQL Server: what the in-memory fakes cannot see — the set's JSON column read
/// back into its choices, a change inside the list detected by its comparer, the key that makes two first saves for
/// one record collide, and the activity entry filed on the record.
/// </summary>
[Collection(nameof(SqlServerTestCollection))]
public sealed class MetricSetPersistenceIntegrationTests(SqlServerDbContextFixture fixture)
{
    private static readonly KpiSubjectTypeDescriptor Gadget = new("test.metric-set-persistence.gadget", "Gadget", "Gadget");
    private static readonly Instant Timestamp = Instant.FromUtc(2026, 12, 19, 9, 30);

    private static readonly MetricChoice CycleTime = new(
        "test.cycle-time", ShowOnHome: false, new MetricWindow(30, MetricWindowUnit.Days),
        new KpiSampling(KpiSampleStatistic.Median, 85, KpiOutlierMethod.Forecasting));

    private static readonly MetricChoice Velocity = new("test.velocity", Window: new MetricWindow(5, MetricWindowUnit.Periods));

    private static readonly MetricChoice Wip = new("test.wip");

    [Fact]
    public async Task Save_ShouldKeepEveryChoiceAndSetting_InOrder()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var subjectId = Guid.CreateVersion7();
        await using (var context = fixture.CreateContext())
        {
            context.MetricSets.Add(MetricSet.Create(Gadget, subjectId, [Wip], [CycleTime, Velocity, Wip], EventActor.System, Timestamp).Value);

            // Act
            await context.SaveChangesAsync(cancellationToken);
        }

        // Assert
        await using var reader = fixture.CreateContext();
        var stored = await reader.MetricSets.SingleAsync(s => s.SubjectType == Gadget.Key && s.SubjectId == subjectId, cancellationToken);
        stored.Id.Should().Be(MetricSet.IdFor(Gadget.Key, subjectId));
        stored.Metrics.Should().Equal(CycleTime, Velocity, Wip);
    }

    [Fact]
    public async Task Save_ShouldWriteAChangedSet()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var subjectId = Guid.CreateVersion7();
        var id = MetricSet.IdFor(Gadget.Key, subjectId);
        await using (var context = fixture.CreateContext())
        {
            context.MetricSets.Add(MetricSet.Create(Gadget, subjectId, [], [Velocity], EventActor.System, Timestamp).Value);
            await context.SaveChangesAsync(cancellationToken);
        }

        await using (var context = fixture.CreateContext())
        {
            var set = await context.MetricSets.SingleAsync(s => s.Id == id, cancellationToken);
            set.ChangeMetrics(Gadget, [Velocity with { ShowOnHome = false }, Wip], EventActor.System, Timestamp).Value.Should().BeTrue();

            // Act
            await context.SaveChangesAsync(cancellationToken);
        }

        // Assert
        await using var reader = fixture.CreateContext();
        var stored = await reader.MetricSets.SingleAsync(s => s.Id == id, cancellationToken);
        stored.Metrics.Should().Equal(Velocity with { ShowOnHome = false }, Wip);
    }

    [Fact]
    public async Task Save_ShouldRefuseASecondSetForTheSameRecord()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var subjectId = Guid.CreateVersion7();
        await using (var context = fixture.CreateContext())
        {
            context.MetricSets.Add(MetricSet.Create(Gadget, subjectId, [], [Velocity], EventActor.System, Timestamp).Value);
            await context.SaveChangesAsync(cancellationToken);
        }

        await using var second = fixture.CreateContext();
        second.MetricSets.Add(MetricSet.Create(Gadget, subjectId, [], [Wip], EventActor.System, Timestamp).Value);

        // Act
        var act = () => second.SaveChangesAsync(cancellationToken);

        // Assert
        await act.Should().ThrowAsync<DbUpdateException>();
    }

    [Fact]
    public async Task Save_ShouldFileTheChangeOnTheRecordsActivity()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var subjectId = Guid.CreateVersion7();
        await using (var context = fixture.CreateContext())
        {
            context.MetricSets.Add(MetricSet.Create(Gadget, subjectId, [Wip], [Velocity], EventActor.System, Timestamp).Value);

            // Act
            await context.SaveChangesAsync(cancellationToken);
        }

        // Assert
        await using var reader = fixture.CreateContext();
        var related = await reader.ActivityLogs
            .Where(a => a.AggregateId == MetricSet.IdFor(Gadget.Key, subjectId))
            .SelectMany(a => a.RelatedAggregates, (a, r) => new { a.AggregateType, Related = r.AggregateType, r.AggregateId })
            .ToListAsync(cancellationToken);
        related.Should().ContainSingle().Which.Should().Be(new { AggregateType = "MetricSet", Related = "Gadget", AggregateId = subjectId });
    }

    [Fact]
    public async Task Save_ShouldFileAResetOnTheRecordsActivity_AsTheRowIsRemoved()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var subjectId = Guid.CreateVersion7();
        var id = MetricSet.IdFor(Gadget.Key, subjectId);
        await using (var context = fixture.CreateContext())
        {
            context.MetricSets.Add(MetricSet.Create(Gadget, subjectId, [], [Velocity], EventActor.System, Timestamp).Value);
            await context.SaveChangesAsync(cancellationToken);
        }

        await using (var context = fixture.CreateContext())
        {
            var set = await context.MetricSets.SingleAsync(s => s.Id == id, cancellationToken);
            set.Reset(Gadget, [Wip], EventActor.System, Timestamp);
            context.MetricSets.Remove(set);

            // Act
            await context.SaveChangesAsync(cancellationToken);
        }

        // Assert
        await using var reader = fixture.CreateContext();
        (await reader.MetricSets.AnyAsync(s => s.Id == id, cancellationToken)).Should().BeFalse();
        var entries = await reader.ActivityLogs
            .Where(a => a.AggregateId == id)
            .Select(a => new { a.EventType, Related = a.RelatedAggregates.Select(r => r.AggregateId).ToList() })
            .ToListAsync(cancellationToken);
        entries.Should().HaveCount(2);
        entries.Should().ContainSingle(e => e.EventType.Contains("MetricSetReset"))
            .Which.Related.Should().Equal(subjectId);
    }

    [Fact]
    public async Task Save_ShouldRefuseAChangeToASetChangedSinceItWasRead()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var subjectId = Guid.CreateVersion7();
        var id = MetricSet.IdFor(Gadget.Key, subjectId);
        await using (var context = fixture.CreateContext())
        {
            context.MetricSets.Add(MetricSet.Create(Gadget, subjectId, [], [Velocity], EventActor.System, Timestamp).Value);
            await context.SaveChangesAsync(cancellationToken);
        }

        await using var first = fixture.CreateContext();
        await using var second = fixture.CreateContext();
        var mine = await first.MetricSets.SingleAsync(s => s.Id == id, cancellationToken);
        var theirs = await second.MetricSets.SingleAsync(s => s.Id == id, cancellationToken);
        theirs.ChangeMetrics(Gadget, [Wip], EventActor.System, Timestamp);
        await second.SaveChangesAsync(cancellationToken);
        mine.ChangeMetrics(Gadget, [CycleTime], EventActor.System, Timestamp);

        // Act
        var act = () => first.SaveChangesAsync(cancellationToken);

        // Assert
        await act.Should().ThrowAsync<DbUpdateConcurrencyException>();
    }

    [Fact]
    public async Task Save_ShouldRefuseARemovalOfASetAlreadyRemoved_LeavingNoRow()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var subjectId = Guid.CreateVersion7();
        var id = MetricSet.IdFor(Gadget.Key, subjectId);
        await using (var context = fixture.CreateContext())
        {
            context.MetricSets.Add(MetricSet.Create(Gadget, subjectId, [], [Velocity], EventActor.System, Timestamp).Value);
            await context.SaveChangesAsync(cancellationToken);
        }

        await using var first = fixture.CreateContext();
        await using var second = fixture.CreateContext();
        var mine = await first.MetricSets.SingleAsync(s => s.Id == id, cancellationToken);
        var theirs = await second.MetricSets.SingleAsync(s => s.Id == id, cancellationToken);
        second.MetricSets.Remove(theirs);
        await second.SaveChangesAsync(cancellationToken);
        first.MetricSets.Remove(mine);

        // Act
        var act = () => first.SaveChangesAsync(cancellationToken);

        // Assert
        await act.Should().ThrowAsync<DbUpdateConcurrencyException>();
        (await first.MetricSets.AsNoTracking().AnyAsync(s => s.Id == id, cancellationToken)).Should().BeFalse();
    }
}
