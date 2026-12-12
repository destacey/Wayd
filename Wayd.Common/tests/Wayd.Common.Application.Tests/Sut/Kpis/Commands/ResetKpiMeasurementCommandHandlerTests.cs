using AwesomeAssertions;
using NodaTime;
using Wayd.Common.Application.Kpis.Commands;
using Wayd.Common.Application.Tests.Infrastructure;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Kpis;

namespace Wayd.Common.Application.Tests.Sut.Kpis.Commands;

public sealed class ResetKpiMeasurementCommandHandlerTests
{
    private static readonly LocalDate AsOf = new(2026, 11, 8);

    private readonly KpiTestHarness _harness = new();

    private ResetKpiMeasurementCommandHandler CreateHandler() => new(_harness.Scope());

    [Fact]
    public async Task Handle_ShouldPutTheComputedValueBack_AndSave()
    {
        // Arrange
        var kpi = _harness.AddMetricKpi(new LocalDate(2026, 2, 16));
        var measurement = kpi.RecordComputedMeasurement(AsOf, new KpiComputedValue(6, 4), KpiMeasurementState.Provisional, AsOf, EventActor.System, _harness.DateTimeProvider.Now).Value;
        kpi.CorrectMeasurement(measurement.Id, 5, null, null, EventActor.System, _harness.DateTimeProvider.Now);

        // Act
        var result = await CreateHandler().Handle(
            new ResetKpiMeasurementCommand(KpiTestHarness.Gadget.Key, _harness.SubjectId, kpi.Id, measurement.Id),
            TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        measurement.Value.Should().Be(6);
        measurement.Source.Should().Be(KpiMeasurementSource.System);
        _harness.DbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_ShouldFail_WithoutSaving_ForAValueNeverCorrected()
    {
        // Arrange
        var kpi = _harness.AddMetricKpi(new LocalDate(2026, 2, 16));
        var measurement = kpi.RecordComputedMeasurement(AsOf, new KpiComputedValue(6, 4), KpiMeasurementState.Provisional, AsOf, EventActor.System, _harness.DateTimeProvider.Now).Value;

        // Act
        var result = await CreateHandler().Handle(
            new ResetKpiMeasurementCommand(KpiTestHarness.Gadget.Key, _harness.SubjectId, kpi.Id, measurement.Id),
            TestContext.Current.CancellationToken);

        // Assert
        result.Error.Should().Be(KpiErrors.MeasurementNotCorrected);
        _harness.DbContext.SaveChangesCallCount.Should().Be(0);
    }
}
