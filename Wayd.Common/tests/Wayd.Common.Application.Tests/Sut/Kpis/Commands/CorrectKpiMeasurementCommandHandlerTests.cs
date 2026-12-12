using AwesomeAssertions;
using NodaTime;
using Wayd.Common.Application.Kpis;
using Wayd.Common.Application.Kpis.Commands;
using Wayd.Common.Application.Tests.Infrastructure;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Kpis;

namespace Wayd.Common.Application.Tests.Sut.Kpis.Commands;

public sealed class CorrectKpiMeasurementCommandHandlerTests
{
    private static readonly LocalDate AsOf = new(2026, 11, 8);

    private readonly KpiTestHarness _harness = new();

    private CorrectKpiMeasurementCommandHandler CreateHandler() => new(_harness.Scope());

    private (Kpi Kpi, KpiMeasurement Measurement) Computed()
    {
        var kpi = _harness.AddMetricKpi(new LocalDate(2026, 2, 16));
        var measurement = kpi.RecordComputedMeasurement(AsOf, new KpiComputedValue(6, 4), KpiMeasurementState.Provisional, AsOf, EventActor.System, _harness.DateTimeProvider.Now).Value;
        kpi.ClearDomainEvents();
        return (kpi, measurement);
    }

    [Fact]
    public async Task Handle_ShouldCorrectTheValue_ByTheCaller_KeepingTheComputedValue()
    {
        // Arrange
        var (kpi, measurement) = Computed();

        // Act
        var result = await CreateHandler().Handle(
            new CorrectKpiMeasurementCommand(KpiTestHarness.Gadget.Key, _harness.SubjectId, kpi.Id, measurement.Id, 5, "Two items mis-sized."),
            TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        measurement.Value.Should().Be(5);
        measurement.ComputedValue.Should().Be(6);
        measurement.Source.Should().Be(KpiMeasurementSource.Corrected);
        measurement.MeasuredById.Should().Be(_harness.EmployeeId);
        measurement.Note.Should().Be("Two items mis-sized.");
        _harness.DbContext.TouchedKpis.Should().Equal(kpi);
        _harness.DbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_ShouldBeNotFound_ForAnUnknownMeasurement()
    {
        // Arrange
        var (kpi, _) = Computed();

        // Act
        var result = await CreateHandler().Handle(
            new CorrectKpiMeasurementCommand(KpiTestHarness.Gadget.Key, _harness.SubjectId, kpi.Id, Guid.NewGuid(), 5, null),
            TestContext.Current.CancellationToken);

        // Assert
        result.Error.Should().Be(KpiAccessErrors.NotFound);
        _harness.DbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldBeForbidden_WithoutManagingTheRecord()
    {
        // Arrange
        var (kpi, measurement) = Computed();
        _harness.Subject(canManage: false);
        _harness.Administer(false);

        // Act
        var result = await CreateHandler().Handle(
            new CorrectKpiMeasurementCommand(KpiTestHarness.Gadget.Key, _harness.SubjectId, kpi.Id, measurement.Id, 5, null),
            TestContext.Current.CancellationToken);

        // Assert
        result.Error.Should().Be(KpiAccessErrors.CannotManage);
        measurement.Value.Should().Be(6);
        _harness.DbContext.SaveChangesCallCount.Should().Be(0);
    }
}
