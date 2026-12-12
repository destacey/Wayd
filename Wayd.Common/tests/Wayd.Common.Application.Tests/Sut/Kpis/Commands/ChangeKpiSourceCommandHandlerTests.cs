using AwesomeAssertions;
using NodaTime;
using Wayd.Common.Application.Kpis;
using Wayd.Common.Application.Kpis.Commands;
using Wayd.Common.Application.Kpis.Metrics;
using Wayd.Common.Application.Tests.Infrastructure;

using Wayd.Common.Domain.Kpis;

namespace Wayd.Common.Application.Tests.Sut.Kpis.Commands;

public sealed class ChangeKpiSourceCommandHandlerTests
{
    private static readonly LocalDate Anchor = new(2026, 10, 26);

    private readonly KpiTestHarness _harness = new();

    private ChangeKpiSourceCommandHandler CreateHandler() => new(_harness.Scope(), _harness.Snapshotter());

    private ChangeKpiSourceCommand Command(Guid kpiId, KpiMetricSourceInput? metric, LocalDate? backfillFrom = null) =>
        new(KpiTestHarness.Gadget.Key, _harness.SubjectId, kpiId, metric, backfillFrom);

    private static KpiMetricSourceInput Weekly(IsoDayOfWeek? weekday = null) =>
        new(FakeKpiMetric.Cycle.Code, KpiSnapshotFrequency.Weekly, weekday);

    [Fact]
    public async Task Handle_ShouldSourceTheKpiFromTheMetric_OnSundayWhenNoWeekdayIsGiven()
    {
        // Arrange
        var kpi = _harness.AddKpi(window: KpiMeasurementWindow.Cumulative(Anchor));

        // Act
        var result = await CreateHandler().Handle(Command(kpi.Id, Weekly()), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        result.Value.Should().Be(KpiSnapshotRun.None);
        kpi.Source.Should().Be(KpiSource.Metric);
        kpi.Metric.Should().Be(new KpiMetricSource(FakeKpiMetric.Cycle.Code, KpiSnapshotSchedule.Weekly(IsoDayOfWeek.Sunday)));
        kpi.Measurements.Should().BeEmpty();
        _harness.DbContext.TouchedKpis.Should().Equal(kpi);
        _harness.DbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_ShouldComputeHistory_WhenABackfillDateIsGiven()
    {
        // Arrange
        var kpi = _harness.AddKpi(window: KpiMeasurementWindow.Cumulative(Anchor));
        _harness.Metric.Returns(new LocalDate(2026, 11, 1), 5).Returns(new LocalDate(2026, 11, 8), 6).Returns(new LocalDate(2026, 11, 15), 7);

        // Act
        var result = await CreateHandler().Handle(Command(kpi.Id, Weekly(), Anchor), TestContext.Current.CancellationToken);

        // Assert
        result.Value.Should().Be(new KpiSnapshotRun(3, 0, 0, 0));
        kpi.Measurements.Select(m => m.Value).Order().Should().Equal(5, 6, 7);
        _harness.DbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_ShouldReturnToHandEntry_KeepingTheComputedValues()
    {
        // Arrange
        var kpi = _harness.AddMetricKpi(Anchor);
        _harness.Metric.Returns(new LocalDate(2026, 11, 15), 7);
        await _harness.Snapshotter().TakeDueAndSettle(kpi, await _harness.Snapshotter().Clock(TestContext.Current.CancellationToken), TestContext.Current.CancellationToken);

        // Act
        var result = await CreateHandler().Handle(Command(kpi.Id, null), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        kpi.Source.Should().Be(KpiSource.Manual);
        kpi.Metric.Should().BeNull();
        kpi.Measurements.Should().ContainSingle().Which.Source.Should().Be(KpiMeasurementSource.System);
        _harness.DbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_ShouldFail_WithoutSaving_WhenTheMetricCannotMeasureTheWindow()
    {
        // Arrange
        var kpi = _harness.AddKpi();

        // Act
        var result = await CreateHandler().Handle(Command(kpi.Id, Weekly()), TestContext.Current.CancellationToken);

        // Assert
        result.Error.Should().Be(KpiErrors.MetricWindowNotSupported(FakeKpiMetric.Cycle.Name));
        kpi.Source.Should().Be(KpiSource.Manual);
        _harness.DbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldBeForbidden_WithoutManagingTheRecord()
    {
        // Arrange
        var kpi = _harness.AddKpi(window: KpiMeasurementWindow.Cumulative(Anchor));
        _harness.Subject(canManage: false);
        _harness.Administer(false);

        // Act
        var result = await CreateHandler().Handle(Command(kpi.Id, Weekly()), TestContext.Current.CancellationToken);

        // Assert
        result.Error.Should().Be(KpiAccessErrors.CannotManage);
        kpi.Source.Should().Be(KpiSource.Manual);
        _harness.DbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public void Validator_ShouldRefuseABackfill_WithoutAMetric()
    {
        // Arrange
        var command = Command(Guid.NewGuid(), null, Anchor);

        // Act
        var result = new ChangeKpiSourceCommandValidator().Validate(command);

        // Assert
        result.Errors.Should().ContainSingle(e => e.PropertyName == nameof(ChangeKpiSourceCommand.BackfillFrom));
    }
}
