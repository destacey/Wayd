using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NodaTime;
using Wayd.Common.Application.Kpis.Commands;
using Wayd.Common.Application.Kpis.Metrics;
using Wayd.Common.Application.Tests.Infrastructure;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Kpis;

namespace Wayd.Common.Application.Tests.Sut.Kpis.Commands;

public sealed class TakeKpiSnapshotsCommandHandlerTests
{
    private static readonly LocalDate Anchor = new(2026, 2, 16);
    private static readonly LocalDate LatestDue = new(2026, 11, 15);

    private readonly KpiTestHarness _harness = new();

    private TakeKpiSnapshotsCommandHandler CreateHandler() =>
        new(_harness.DbContext, _harness.Snapshotter(), NullLogger<TakeKpiSnapshotsCommandHandler>.Instance);

    [Fact]
    public async Task Handle_ShouldSnapshotEveryOpenMetricKpi_SavingEachOnItsOwn()
    {
        // Arrange
        var first = _harness.AddMetricKpi(Anchor);
        var second = _harness.AddMetricKpi(Anchor, subjectId: Guid.NewGuid());
        var closed = _harness.AddMetricKpi(Anchor, subjectId: Guid.NewGuid());
        closed.Close(EventActor.System, _harness.DateTimeProvider.Now);
        var manual = _harness.AddKpi(window: KpiMeasurementWindow.Cumulative(Anchor));
        _harness.Metric.Returns(LatestDue, 6);

        // Act
        var result = await CreateHandler().Handle(new TakeKpiSnapshotsCommand(), TestContext.Current.CancellationToken);

        // Assert
        result.Value.Should().Be(new KpiSnapshotRun(2, 0, 0, 0));
        first.Measurements.Should().ContainSingle();
        second.Measurements.Should().ContainSingle();
        closed.Measurements.Should().BeEmpty();
        manual.Measurements.Should().BeEmpty();
        _harness.DbContext.SaveChangesCallCount.Should().Be(2);
    }

    [Fact]
    public async Task Handle_ShouldNotSave_AKpiWithNothingToRecord()
    {
        // Arrange
        _harness.AddMetricKpi(Anchor);

        // Act
        var result = await CreateHandler().Handle(new TakeKpiSnapshotsCommand(), TestContext.Current.CancellationToken);

        // Assert
        result.Value.Should().Be(new KpiSnapshotRun(0, 1, 0, 0));
        _harness.DbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldCarryOn_AfterOneKpiFailsToSave_DiscardingItsChanges()
    {
        // Arrange
        _harness.AddMetricKpi(Anchor);
        _harness.AddMetricKpi(Anchor, subjectId: Guid.NewGuid());
        _harness.Metric.Returns(LatestDue, 6);
        _harness.DbContext.NextSaveThrows = new DbUpdateConcurrencyException("Changed at the same moment.");

        // Act
        var result = await CreateHandler().Handle(new TakeKpiSnapshotsCommand(), TestContext.Current.CancellationToken);

        // Assert — the second KPI still saved, and the run reports that it did not do all its work
        result.IsFailure.Should().BeTrue();
        result.Error.Should().StartWith("1 of 2 KPIs");
        _harness.DbContext.DiscardCallCount.Should().Be(1);
        _harness.DbContext.SaveChangesCallCount.Should().Be(2);
    }

    [Fact]
    public async Task Handle_ShouldCarryOn_AfterAMetricThrows()
    {
        // Arrange
        var first = _harness.AddMetricKpi(Anchor);
        var second = _harness.AddMetricKpi(Anchor, subjectId: Guid.NewGuid());
        _harness.Metric.Returns(LatestDue, 6).ThrowsFor(first.SubjectId);

        // Act
        var result = await CreateHandler().Handle(new TakeKpiSnapshotsCommand(), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        first.Measurements.Should().BeEmpty();
        second.Measurements.Should().ContainSingle();
        _harness.DbContext.DiscardCallCount.Should().Be(1);
        _harness.DbContext.SaveChangesCallCount.Should().Be(1);
    }
}
