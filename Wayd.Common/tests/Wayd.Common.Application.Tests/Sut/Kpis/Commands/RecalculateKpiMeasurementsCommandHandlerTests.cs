using AwesomeAssertions;
using NodaTime;
using Wayd.Common.Application.Kpis;
using Wayd.Common.Application.Kpis.Commands;
using Wayd.Common.Application.Tests.Infrastructure;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Kpis;

namespace Wayd.Common.Application.Tests.Sut.Kpis.Commands;

public sealed class RecalculateKpiMeasurementsCommandHandlerTests
{
    // Today is 16 November 2026 and the settle period 14 days: 1 November has passed it, 8 November has not.
    private static readonly LocalDate Anchor = new(2026, 2, 16);
    private static readonly LocalDate Settled = new(2026, 11, 1);
    private static readonly LocalDate Recent = new(2026, 11, 8);

    private readonly KpiTestHarness _harness = new();

    private RecalculateKpiMeasurementsCommandHandler CreateHandler() => new(_harness.Scope(), _harness.Snapshotter());

    private RecalculateKpiMeasurementsCommand Command(Guid kpiId, Guid? measurementId = null, bool confirm = false) =>
        new(KpiTestHarness.Gadget.Key, _harness.SubjectId, kpiId, measurementId, confirm);

    private KpiMeasurement Computed(Kpi kpi, LocalDate asOf, double value, KpiMeasurementState state)
    {
        var measurement = kpi.RecordComputedMeasurement(asOf, new KpiComputedValue(value, 4), state, asOf, EventActor.System, _harness.DateTimeProvider.Now).Value;
        kpi.ClearDomainEvents();
        return measurement;
    }

    [Fact]
    public async Task Handle_ShouldReplaceProvisionalValues_AndMakeSettledOnesFinal()
    {
        // Arrange
        var kpi = _harness.AddMetricKpi(Anchor);
        var old = Computed(kpi, Settled, 6, KpiMeasurementState.Provisional);
        var recent = Computed(kpi, Recent, 6, KpiMeasurementState.Provisional);
        _harness.Metric.Returns(Settled, 7).Returns(Recent, 8);

        // Act
        var result = await CreateHandler().Handle(Command(kpi.Id), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        result.Value.Applied.Should().BeTrue();
        result.Value.RequiresConfirmation.Should().BeFalse();
        result.Value.Changes.Select(c => (c.PeriodEnd, c.PreviousValue, c.NewValue)).Should().Equal((Settled, 6d, 7d), (Recent, 6d, 8d));
        old.State.Should().Be(KpiMeasurementState.Final);
        recent.State.Should().Be(KpiMeasurementState.Provisional);
        recent.Value.Should().Be(8);
        _harness.DbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_ShouldChangeNothing_WhenAFinalValueWouldChangeUnconfirmed()
    {
        // Arrange
        var kpi = _harness.AddMetricKpi(Anchor);
        var final = Computed(kpi, Settled, 6, KpiMeasurementState.Final);
        var recent = Computed(kpi, Recent, 6, KpiMeasurementState.Provisional);
        _harness.Metric.Returns(Settled, 7).Returns(Recent, 8);

        // Act
        var result = await CreateHandler().Handle(Command(kpi.Id), TestContext.Current.CancellationToken);

        // Assert
        result.Value.Applied.Should().BeFalse();
        result.Value.RequiresConfirmation.Should().BeTrue();
        result.Value.Changes.Should().ContainSingle(c => c.MeasurementId == final.Id && c.PreviousValue == 6 && c.NewValue == 7 && c.State == KpiMeasurementState.Final);
        final.Value.Should().Be(6);
        recent.Value.Should().Be(6);
        _harness.DbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldReplaceAFinalValue_OnceConfirmed()
    {
        // Arrange
        var kpi = _harness.AddMetricKpi(Anchor);
        var final = Computed(kpi, Settled, 6, KpiMeasurementState.Final);
        _harness.Metric.Returns(Settled, 7);

        // Act
        var result = await CreateHandler().Handle(Command(kpi.Id, confirm: true), TestContext.Current.CancellationToken);

        // Assert
        result.Value.Applied.Should().BeTrue();
        result.Value.RequiresConfirmation.Should().BeTrue();
        final.Value.Should().Be(7);
        final.State.Should().Be(KpiMeasurementState.Final);
        _harness.DbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_ShouldLeaveCorrectedAndHandEnteredValuesAlone_CountingTheCorrected()
    {
        // Arrange
        var kpi = _harness.AddMetricKpi(Anchor);
        var corrected = Computed(kpi, Settled, 6, KpiMeasurementState.Provisional);
        kpi.CorrectMeasurement(corrected.Id, 5, null, null, EventActor.System, _harness.DateTimeProvider.Now);
        var entered = kpi.AddMeasurement(KpiTestHarness.AsOf(9, Recent), KpiTestHarness.Zone, EventActor.System, _harness.DateTimeProvider.Now).Value;
        _harness.Metric.Returns(Settled, 7).Returns(Recent, 8);

        // Act
        var result = await CreateHandler().Handle(Command(kpi.Id), TestContext.Current.CancellationToken);

        // Assert
        result.Value.Changes.Should().BeEmpty();
        result.Value.SkippedCorrected.Should().Be(1);
        corrected.Value.Should().Be(5);
        entered.Value.Should().Be(9);
        _harness.DbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldRemoveAValue_TheMetricNoLongerHas()
    {
        // Arrange
        var kpi = _harness.AddMetricKpi(Anchor);
        var measurement = Computed(kpi, Recent, 6, KpiMeasurementState.Provisional);

        // Act
        var result = await CreateHandler().Handle(Command(kpi.Id, measurement.Id), TestContext.Current.CancellationToken);

        // Assert
        result.Value.Changes.Should().ContainSingle().Which.NewValue.Should().BeNull();
        kpi.Measurements.Should().BeEmpty();
        _harness.DbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_ShouldRefuse_OneCorrectedValue()
    {
        // Arrange
        var kpi = _harness.AddMetricKpi(Anchor);
        var corrected = Computed(kpi, Recent, 6, KpiMeasurementState.Provisional);
        kpi.CorrectMeasurement(corrected.Id, 5, null, null, EventActor.System, _harness.DateTimeProvider.Now);

        // Act
        var result = await CreateHandler().Handle(Command(kpi.Id, corrected.Id), TestContext.Current.CancellationToken);

        // Assert
        result.Error.Should().Be(KpiErrors.MeasurementCorrected);
        _harness.DbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldFail_ForAKpiEnteredByHand()
    {
        // Arrange
        var kpi = _harness.AddKpi(window: KpiMeasurementWindow.Cumulative(Anchor));

        // Act
        var result = await CreateHandler().Handle(Command(kpi.Id), TestContext.Current.CancellationToken);

        // Assert
        result.Error.Should().Be(KpiErrors.NotMetricSourced);
    }

    [Fact]
    public async Task Handle_ShouldBeNotFound_ForAMeasurementOfAnotherKpi()
    {
        // Arrange
        var kpi = _harness.AddMetricKpi(Anchor);

        // Act
        var result = await CreateHandler().Handle(Command(kpi.Id, Guid.NewGuid()), TestContext.Current.CancellationToken);

        // Assert
        result.Error.Should().Be(KpiAccessErrors.NotFound);
    }
}
