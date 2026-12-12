using AwesomeAssertions;
using NodaTime;
using Wayd.Common.Application.Kpis.Metrics;
using Wayd.Common.Application.Tests.Infrastructure;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Kpis;

namespace Wayd.Common.Application.Tests.Sut.Kpis.Metrics;

public sealed class KpiSnapshotterTests
{
    // The harness's today is Monday 16 November 2026, so the latest due snapshot day is Sunday the 15th, and a value as
    // of 2 November or earlier has passed the 14-day settle period.
    private static readonly LocalDate Anchor = new(2026, 2, 16);
    private static readonly LocalDate LatestDue = new(2026, 11, 15);
    private static readonly LocalDate Today = new(2026, 11, 16);

    private readonly KpiTestHarness _harness = new();

    private async Task<KpiSnapshotClock> Clock() => await _harness.Snapshotter().Clock(TestContext.Current.CancellationToken);

    [Fact]
    public async Task Clock_ShouldReadTodayInTheSystemZone_AndTheSettlePeriod()
    {
        // Arrange
        _harness.SettleDays = 21;

        // Act
        var clock = await Clock();

        // Assert
        clock.Today.Should().Be(Today);
        clock.Now.Should().Be(_harness.DateTimeProvider.Now);
        clock.SettleDays.Should().Be(21);
    }

    [Theory]
    [InlineData(2, true)] // 2 + 14 days is today: settled
    [InlineData(3, false)] // a day later is not yet
    public void Clock_IsSettled_OnceTheSettlePeriodHasFullyPassed(int day, bool settled)
    {
        // Arrange
        var clock = new KpiSnapshotClock(Today, _harness.DateTimeProvider.Now, 14);

        // Act
        var isSettled = clock.IsSettled(new LocalDate(2026, 11, day));

        // Assert
        isSettled.Should().Be(settled);
    }

    [Fact]
    public async Task TakeDueAndSettle_ShouldRecordTheLatestDueDay_AsAProvisionalValueOverTheWindow()
    {
        // Arrange
        var kpi = _harness.AddMetricKpi(Anchor);
        _harness.Metric.Returns(LatestDue, 6.5, 12);

        // Act
        var run = await _harness.Snapshotter().TakeDueAndSettle(kpi, await Clock(), TestContext.Current.CancellationToken);

        // Assert
        run.IsSuccess.Should().BeTrue(run.IsFailure ? run.Error : null);
        run.Value.Should().Be(new KpiSnapshotRun(1, 0, 0, 0));
        _harness.Metric.Asked.Should().Equal(new KpiPeriod(Anchor, LatestDue));
        var measurement = kpi.Measurements.Should().ContainSingle().Subject;
        measurement.PeriodEnd.Should().Be(LatestDue);
        measurement.Value.Should().Be(6.5);
        measurement.SampleSize.Should().Be(12);
        measurement.State.Should().Be(KpiMeasurementState.Provisional);
        measurement.MeasuredOn.Should().Be(Today);
    }

    [Fact]
    public async Task TakeDueAndSettle_ShouldRecordNothing_WhenTheMetricHasNoValue()
    {
        // Arrange
        var kpi = _harness.AddMetricKpi(Anchor);

        // Act
        var run = await _harness.Snapshotter().TakeDueAndSettle(kpi, await Clock(), TestContext.Current.CancellationToken);

        // Assert
        run.Value.Should().Be(new KpiSnapshotRun(0, 1, 0, 0));
        kpi.Measurements.Should().BeEmpty();
    }

    [Fact]
    public async Task TakeDueAndSettle_ShouldNotAskTheMetricAgain_WhenTheDueDayIsTaken()
    {
        // Arrange
        var kpi = _harness.AddMetricKpi(Anchor);
        kpi.RecordComputedMeasurement(LatestDue, new KpiComputedValue(6, 3), KpiMeasurementState.Provisional, Today, EventActor.System, _harness.DateTimeProvider.Now);

        // Act
        var run = await _harness.Snapshotter().TakeDueAndSettle(kpi, await Clock(), TestContext.Current.CancellationToken);

        // Assert
        run.Value.Should().Be(KpiSnapshotRun.None);
        _harness.Metric.Asked.Should().BeEmpty();
    }

    [Fact]
    public async Task TakeDueAndSettle_ShouldCatchUp_TheDaysMissedSinceTheLastComputedValue()
    {
        // Arrange — the last computed value is as of 25 October; runs for the three Sundays after it were missed
        var kpi = _harness.AddMetricKpi(Anchor);
        kpi.RecordComputedMeasurement(new LocalDate(2026, 10, 25), new KpiComputedValue(5, 3), KpiMeasurementState.Final, Today, EventActor.System, _harness.DateTimeProvider.Now);
        _harness.Metric.Returns(new LocalDate(2026, 11, 1), 6).Returns(new LocalDate(2026, 11, 8), 7).Returns(LatestDue, 8);

        // Act
        var run = await _harness.Snapshotter().TakeDueAndSettle(kpi, await Clock(), TestContext.Current.CancellationToken);

        // Assert
        run.Value.Recorded.Should().Be(3);
        kpi.Measurements.Select(m => m.PeriodEnd).Order().Should().Equal(
            new LocalDate(2026, 10, 25), new LocalDate(2026, 11, 1), new LocalDate(2026, 11, 8), LatestDue);
    }

    [Fact]
    public async Task TakeDueAndSettle_ShouldCatchUpNoMoreThanTheLimit()
    {
        // Arrange — the last computed value is a year old
        var kpi = _harness.AddMetricKpi(new LocalDate(2025, 1, 6));
        kpi.RecordComputedMeasurement(new LocalDate(2025, 11, 16), new KpiComputedValue(5, 3), KpiMeasurementState.Final, Today, EventActor.System, _harness.DateTimeProvider.Now);

        // Act
        await _harness.Snapshotter().TakeDueAndSettle(kpi, await Clock(), TestContext.Current.CancellationToken);

        // Assert
        _harness.Metric.Asked.Should().HaveCount(KpiSnapshotter.MaxCatchUpDays);
        _harness.Metric.Asked[^1].End.Should().Be(LatestDue);
    }

    [Fact]
    public async Task TakeDueAndSettle_ShouldNotCatchUp_PastHandEnteredHistory()
    {
        // Arrange — a KPI switched to a metric after months of values entered by hand
        var kpi = _harness.AddMetricKpi(Anchor);
        kpi.AddMeasurement(KpiTestHarness.AsOf(5, new LocalDate(2026, 3, 1)), KpiTestHarness.Zone, EventActor.System, _harness.DateTimeProvider.Now);

        // Act
        await _harness.Snapshotter().TakeDueAndSettle(kpi, await Clock(), TestContext.Current.CancellationToken);

        // Assert
        _harness.Metric.Asked.Select(p => p.End).Should().Equal(LatestDue);
    }

    [Fact]
    public async Task TakeDueAndSettle_ShouldTakeNothingBeforeACumulativeAnchor()
    {
        // Arrange
        var kpi = _harness.AddMetricKpi(Today);

        // Act
        var run = await _harness.Snapshotter().TakeDueAndSettle(kpi, await Clock(), TestContext.Current.CancellationToken);

        // Assert
        run.Value.Should().Be(KpiSnapshotRun.None);
        _harness.Metric.Asked.Should().BeEmpty();
    }

    [Fact]
    public async Task TakeDueAndSettle_ShouldSettleOnlyTheProvisionalValuesPastTheSettlePeriod()
    {
        // Arrange
        var kpi = _harness.AddMetricKpi(Anchor);
        var settled = new LocalDate(2026, 11, 1);
        var recent = new LocalDate(2026, 11, 8);
        foreach (var day in new[] { settled, recent })
            kpi.RecordComputedMeasurement(day, new KpiComputedValue(6, 3), KpiMeasurementState.Provisional, day, EventActor.System, _harness.DateTimeProvider.Now);
        _harness.Metric.Returns(settled, 7).Returns(recent, 8).Returns(LatestDue, 9);

        // Act
        var run = await _harness.Snapshotter().TakeDueAndSettle(kpi, await Clock(), TestContext.Current.CancellationToken);

        // Assert
        run.Value.Should().Be(new KpiSnapshotRun(1, 0, 1, 0));
        var byDay = kpi.Measurements.ToDictionary(m => m.PeriodEnd);
        byDay[settled].Value.Should().Be(7);
        byDay[settled].State.Should().Be(KpiMeasurementState.Final);
        byDay[recent].Value.Should().Be(6);
        byDay[recent].State.Should().Be(KpiMeasurementState.Provisional);
    }

    [Fact]
    public async Task TakeDueAndSettle_ShouldRemoveAProvisionalValue_ThatHasNoValueWhenItSettles()
    {
        // Arrange
        var kpi = _harness.AddMetricKpi(Anchor);
        var settled = new LocalDate(2026, 11, 1);
        kpi.RecordComputedMeasurement(settled, new KpiComputedValue(6, 3), KpiMeasurementState.Provisional, settled, EventActor.System, _harness.DateTimeProvider.Now);

        // Act
        var run = await _harness.Snapshotter().TakeDueAndSettle(kpi, await Clock(), TestContext.Current.CancellationToken);

        // Assert — the two Sundays since it have no value either, so nothing is recorded for them
        run.Value.Should().Be(new KpiSnapshotRun(0, 2, 0, 1));
        kpi.Measurements.Should().BeEmpty();
    }

    [Fact]
    public async Task TakeDueAndSettle_ShouldDoNothing_ForAKpiEnteredByHand()
    {
        // Arrange
        var kpi = _harness.AddKpi(window: KpiMeasurementWindow.Cumulative(Anchor));

        // Act
        var run = await _harness.Snapshotter().TakeDueAndSettle(kpi, await Clock(), TestContext.Current.CancellationToken);

        // Assert
        run.Value.Should().Be(KpiSnapshotRun.None);
        _harness.Metric.Asked.Should().BeEmpty();
    }

    [Fact]
    public async Task Backfill_ShouldRecordEachSnapshotDayFromTheAnchor_FinalOncePastTheSettlePeriod()
    {
        // Arrange — the anchor is a Monday, so the first Sunday is the 22nd
        var kpi = _harness.AddMetricKpi(new LocalDate(2026, 10, 19));
        var days = new[] { new LocalDate(2026, 10, 25), new LocalDate(2026, 11, 1), new LocalDate(2026, 11, 8), LatestDue };
        foreach (var day in days)
            _harness.Metric.Returns(day, day.Day);

        // Act
        var run = await _harness.Snapshotter().Backfill(kpi, new LocalDate(2026, 1, 1), await Clock(), EventActor.System, TestContext.Current.CancellationToken);

        // Assert
        run.Value.Should().Be(new KpiSnapshotRun(4, 0, 0, 0));
        kpi.Measurements.OrderBy(m => m.PeriodEnd).Select(m => (m.PeriodEnd, m.Value, m.State)).Should().Equal(
            (days[0], 25d, KpiMeasurementState.Final),
            (days[1], 1d, KpiMeasurementState.Final),
            (days[2], 8d, KpiMeasurementState.Provisional),
            (LatestDue, 15d, KpiMeasurementState.Provisional));
    }

    [Fact]
    public async Task Backfill_ShouldSkipDaysAlreadyMeasured_AndCountDaysWithNoValue()
    {
        // Arrange
        var kpi = _harness.AddMetricKpi(new LocalDate(2026, 10, 26));
        var taken = new LocalDate(2026, 11, 1);
        kpi.AddMeasurement(KpiTestHarness.AsOf(5, taken), KpiTestHarness.Zone, EventActor.System, _harness.DateTimeProvider.Now);
        _harness.Metric.Returns(new LocalDate(2026, 11, 8), 7);

        // Act
        var run = await _harness.Snapshotter().Backfill(kpi, new LocalDate(2026, 10, 26), await Clock(), EventActor.System, TestContext.Current.CancellationToken);

        // Assert
        run.Value.Should().Be(new KpiSnapshotRun(1, 1, 0, 0));
        _harness.Metric.Asked.Select(p => p.End).Should().Equal(new LocalDate(2026, 11, 8), LatestDue);
        kpi.Measurements.Single(m => m.PeriodEnd == taken).Source.Should().Be(KpiMeasurementSource.Manual);
    }

    [Fact]
    public async Task Backfill_ShouldRefuse_MoreSnapshotDaysThanOneRequestComputes()
    {
        // Arrange
        var kpi = _harness.AddMetricKpi(new LocalDate(2000, 1, 3));

        // Act
        var run = await _harness.Snapshotter().Backfill(kpi, new LocalDate(2000, 1, 3), await Clock(), EventActor.System, TestContext.Current.CancellationToken);

        // Assert
        run.Error.Should().Be(KpiMetricErrors.BackfillTooLong);
        _harness.Metric.Asked.Should().BeEmpty();
    }

    [Fact]
    public async Task Compute_ShouldFail_WhenNoModuleComputesTheMetric()
    {
        // Arrange
        var kpi = _harness.AddMetricKpi(Anchor);
        var snapshotter = new KpiSnapshotter([], _harness.Settings.Object, _harness.SystemCalendar, _harness.DateTimeProvider,
            Microsoft.Extensions.Logging.Abstractions.NullLogger<KpiSnapshotter>.Instance);

        // Act
        var result = await snapshotter.Compute(kpi, LatestDue, TestContext.Current.CancellationToken);

        // Assert
        result.Error.Should().Be(KpiMetricErrors.MetricUnavailable(FakeKpiMetric.Cycle.Code));
    }
}
