using AwesomeAssertions;
using NodaTime;
using Wayd.Common.Application.Kpis.Commands;
using Wayd.Common.Application.Kpis.Metrics;
using Wayd.Common.Application.Tests.Infrastructure;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Kpis;

namespace Wayd.Common.Application.Tests.Sut.Kpis.Commands;

public sealed class BackfillKpiMeasurementsCommandHandlerTests
{
    private static readonly LocalDate Anchor = new(2026, 10, 26);

    private readonly KpiTestHarness _harness = new();

    private BackfillKpiMeasurementsCommandHandler CreateHandler() => new(_harness.Scope(), _harness.Snapshotter());

    private BackfillKpiMeasurementsCommand Command(Guid kpiId) =>
        new(KpiTestHarness.Gadget.Key, _harness.SubjectId, kpiId, Anchor);

    [Fact]
    public async Task Handle_ShouldRecordTheHistory_AndSave()
    {
        // Arrange
        var kpi = _harness.AddMetricKpi(Anchor);
        _harness.Metric.Returns(new LocalDate(2026, 11, 1), 5).Returns(new LocalDate(2026, 11, 15), 7);

        // Act
        var result = await CreateHandler().Handle(Command(kpi.Id), TestContext.Current.CancellationToken);

        // Assert
        result.Value.Should().Be(new KpiSnapshotRun(2, 1, 0, 0));
        kpi.Measurements.Select(m => m.PeriodEnd).Order().Should().Equal(new LocalDate(2026, 11, 1), new LocalDate(2026, 11, 15));
        _harness.DbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_ShouldNotSave_WhenNothingWasRecorded()
    {
        // Arrange
        var kpi = _harness.AddMetricKpi(Anchor);

        // Act
        var result = await CreateHandler().Handle(Command(kpi.Id), TestContext.Current.CancellationToken);

        // Assert
        result.Value.Should().Be(new KpiSnapshotRun(0, 3, 0, 0));
        _harness.DbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldFail_OnAClosedKpi()
    {
        // Arrange
        var kpi = _harness.AddMetricKpi(Anchor);
        kpi.Close(EventActor.System, _harness.DateTimeProvider.Now);

        // Act
        var result = await CreateHandler().Handle(Command(kpi.Id), TestContext.Current.CancellationToken);

        // Assert
        result.Error.Should().Be(KpiErrors.KpiClosed);
        _harness.Metric.Asked.Should().BeEmpty();
        _harness.DbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldFail_OnAKpiEnteredByHand()
    {
        // Arrange
        var kpi = _harness.AddKpi(window: KpiMeasurementWindow.Cumulative(Anchor));

        // Act
        var result = await CreateHandler().Handle(Command(kpi.Id), TestContext.Current.CancellationToken);

        // Assert
        result.Error.Should().Be(KpiErrors.NotMetricSourced);
        _harness.DbContext.SaveChangesCallCount.Should().Be(0);
    }
}
