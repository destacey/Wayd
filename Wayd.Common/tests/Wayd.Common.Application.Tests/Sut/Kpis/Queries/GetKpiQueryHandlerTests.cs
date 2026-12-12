using AwesomeAssertions;
using NodaTime;
using Wayd.Common.Application.Kpis.Queries;
using Wayd.Common.Application.Tests.Infrastructure;
using Wayd.Common.Domain.Enums;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Kpis;
using Wayd.Common.Domain.Tests.Data;

namespace Wayd.Common.Application.Tests.Sut.Kpis.Queries;

public sealed class GetKpiQueryHandlerTests
{
    private static readonly LocalDate Jan1 = new(2026, 1, 1);

    private readonly KpiTestHarness _harness = new();
    private readonly EmployeeFaker _employeeFaker = new();

    private GetKpiQueryHandler CreateHandler() => new(_harness.Resolver(), _harness.DbContext, _harness.Snapshotter());

    [Fact]
    public async Task Handle_ShouldMarkAComputedValue_PossiblyStale_WhenItsDataChangedAfterItWasComputed()
    {
        // Arrange
        var now = _harness.DateTimeProvider.Now;
        var kpi = _harness.AddMetricKpi(new LocalDate(2026, 2, 16));
        var stale = kpi.RecordComputedMeasurement(new LocalDate(2026, 11, 1), new KpiComputedValue(6, 4), KpiMeasurementState.Final, new LocalDate(2026, 11, 2), EventActor.System, now).Value;
        var current = kpi.RecordComputedMeasurement(new LocalDate(2026, 11, 8), new KpiComputedValue(5, 4), KpiMeasurementState.Provisional, new LocalDate(2026, 11, 9), EventActor.System, now).Value;
        var unknown = kpi.RecordComputedMeasurement(new LocalDate(2026, 11, 15), new KpiComputedValue(4, 4), KpiMeasurementState.Provisional, new LocalDate(2026, 11, 16), EventActor.System, now).Value;
        _harness.Metric
            .ChangedAt(new LocalDate(2026, 11, 1), now.Plus(Duration.FromHours(1)))
            .ChangedAt(new LocalDate(2026, 11, 8), now.Minus(Duration.FromDays(1)));

        // Act
        var result = await CreateHandler().Handle(new GetKpiQuery(KpiTestHarness.Gadget.Key, _harness.SubjectId, kpi.Id), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        var byId = result.Value!.Measurements.ToDictionary(m => m.Id);
        byId[stale.Id].DataChangedAt.Should().Be(now.Plus(Duration.FromHours(1)));
        byId[stale.Id].PossiblyStale.Should().BeTrue();
        byId[current.Id].DataChangedAt.Should().Be(now.Minus(Duration.FromDays(1)));
        byId[current.Id].PossiblyStale.Should().BeFalse();
        byId[unknown.Id].DataChangedAt.Should().BeNull();
        byId[unknown.Id].PossiblyStale.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_ShouldNeverMarkACorrectedValue_PossiblyStale()
    {
        // Arrange
        var now = _harness.DateTimeProvider.Now;
        var kpi = _harness.AddMetricKpi(new LocalDate(2026, 2, 16));
        var corrected = kpi.RecordComputedMeasurement(new LocalDate(2026, 11, 1), new KpiComputedValue(6, 4), KpiMeasurementState.Final, new LocalDate(2026, 11, 2), EventActor.System, now).Value;
        kpi.CorrectMeasurement(corrected.Id, 5, "Two items mis-sized.", _harness.EmployeeId, EventActor.System, now);
        _harness.Metric.ChangedAt(new LocalDate(2026, 11, 1), now.Plus(Duration.FromHours(1)));

        // Act
        var result = await CreateHandler().Handle(new GetKpiQuery(KpiTestHarness.Gadget.Key, _harness.SubjectId, kpi.Id), TestContext.Current.CancellationToken);

        // Assert
        var measurement = result.Value!.Measurements.Should().ContainSingle().Subject;
        measurement.Source.Should().Be(KpiMeasurementSource.Corrected);
        measurement.DataChangedAt.Should().Be(now.Plus(Duration.FromHours(1)));
        measurement.PossiblyStale.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_ShouldShowNothingStale_WhenTheMetricAnswersForTheWrongNumberOfPeriods()
    {
        // Arrange
        var now = _harness.DateTimeProvider.Now;
        var kpi = _harness.AddMetricKpi(new LocalDate(2026, 2, 16));
        kpi.RecordComputedMeasurement(new LocalDate(2026, 11, 1), new KpiComputedValue(6, 4), KpiMeasurementState.Final, new LocalDate(2026, 11, 2), EventActor.System, now);
        kpi.RecordComputedMeasurement(new LocalDate(2026, 11, 8), new KpiComputedValue(5, 4), KpiMeasurementState.Provisional, new LocalDate(2026, 11, 9), EventActor.System, now);
        _harness.Metric
            .ChangedAt(new LocalDate(2026, 11, 1), now.Plus(Duration.FromHours(1)))
            .ChangedAt(new LocalDate(2026, 11, 8), now.Plus(Duration.FromHours(1)));
        _harness.Metric.AnswersOneShort = true;

        // Act
        var result = await CreateHandler().Handle(new GetKpiQuery(KpiTestHarness.Gadget.Key, _harness.SubjectId, kpi.Id), TestContext.Current.CancellationToken);

        // Assert
        result.Value!.Measurements.Should().HaveCount(2)
            .And.OnlyContain(m => m.DataChangedAt == null && !m.PossiblyStale);
    }

    [Fact]
    public async Task Handle_ShouldStillReadTheKpi_WhenTheMetricCannotSayWhenItsDataChanged()
    {
        // Arrange
        var now = _harness.DateTimeProvider.Now;
        var kpi = _harness.AddMetricKpi(new LocalDate(2026, 2, 16));
        kpi.RecordComputedMeasurement(new LocalDate(2026, 11, 1), new KpiComputedValue(6, 4), KpiMeasurementState.Final, new LocalDate(2026, 11, 2), EventActor.System, now);
        _harness.Metric.ThrowsFor(_harness.SubjectId);

        // Act
        var result = await CreateHandler().Handle(new GetKpiQuery(KpiTestHarness.Gadget.Key, _harness.SubjectId, kpi.Id), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        var measurement = result.Value!.Measurements.Should().ContainSingle().Subject;
        measurement.DataChangedAt.Should().BeNull();
        measurement.PossiblyStale.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_ShouldNotAskTheMetric_AboutAValueEnteredByHand()
    {
        // Arrange
        var now = _harness.DateTimeProvider.Now;
        var kpi = _harness.AddMetricKpi(new LocalDate(2026, 2, 16));
        kpi.AddMeasurement(KpiTestHarness.AsOf(7, new LocalDate(2026, 11, 1)), KpiTestHarness.Zone, EventActor.System, now);
        _harness.Metric.ChangedAt(new LocalDate(2026, 11, 1), now.Plus(Duration.FromHours(1)));

        // Act
        var result = await CreateHandler().Handle(new GetKpiQuery(KpiTestHarness.Gadget.Key, _harness.SubjectId, kpi.Id), TestContext.Current.CancellationToken);

        // Assert
        var measurement = result.Value!.Measurements.Should().ContainSingle().Subject;
        measurement.DataChangedAt.Should().BeNull();
        measurement.PossiblyStale.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_ShouldListEveryMeasurementNewestFirst_NamingWhoTookIt()
    {
        // Arrange
        var taker = _employeeFaker.Generate();
        _harness.DbContext.AddEmployees(taker);
        var kpi = _harness.AddKpi();
        var now = _harness.DateTimeProvider.Now;
        kpi.AddMeasurement(KpiTestHarness.Measurement(12, Jan1, new LocalDate(2026, 1, 31), taker.Id), KpiTestHarness.Zone, EventActor.System, now);
        kpi.AddMeasurement(KpiTestHarness.Measurement(15, new LocalDate(2026, 3, 1), new LocalDate(2026, 3, 31)), KpiTestHarness.Zone, EventActor.System, now);
        kpi.AddMeasurement(KpiTestHarness.Measurement(14, new LocalDate(2026, 2, 1), new LocalDate(2026, 2, 28)), KpiTestHarness.Zone, EventActor.System, now);

        // Act
        var result = await CreateHandler().Handle(new GetKpiQuery(KpiTestHarness.Gadget.Key, _harness.SubjectId, kpi.Id), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        var details = result.Value!;
        details.Measurements.Select(m => m.Value).Should().Equal(15, 14, 12);
        details.Measurements[2].MeasuredBy!.Id.Should().Be(taker.Id);
        details.Measurements[0].MeasuredBy.Should().BeNull();
        details.Kpi.Reading.Value.Should().Be(15);
        details.CanManage.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_ShouldReadEachCheckpoint_AgainstTheLatestMeasurementUnderIt()
    {
        // Arrange
        var kpi = _harness.AddKpi();
        var now = _harness.DateTimeProvider.Now;
        kpi.ChangeCheckpointPlan(
            [
                new KpiCheckpointValues(new LocalDate(2026, 2, 28), "Feb", 12, 11),
                new KpiCheckpointValues(new LocalDate(2026, 4, 30), "Apr", 15, null),
                new KpiCheckpointValues(new LocalDate(2026, 6, 30), "Jun", 18, null),
            ],
            EventActor.System, now);
        kpi.AddMeasurement(KpiTestHarness.Measurement(11.5, Jan1, new LocalDate(2026, 1, 31)), KpiTestHarness.Zone, EventActor.System, now);
        kpi.AddMeasurement(KpiTestHarness.Measurement(13, new LocalDate(2026, 2, 1), new LocalDate(2026, 2, 28)), KpiTestHarness.Zone, EventActor.System, now);
        kpi.AddMeasurement(KpiTestHarness.Measurement(14, new LocalDate(2026, 3, 1), new LocalDate(2026, 3, 31)), KpiTestHarness.Zone, EventActor.System, now);

        // Act
        var result = await CreateHandler().Handle(new GetKpiQuery(KpiTestHarness.Gadget.Key, _harness.SubjectId, kpi.Id), TestContext.Current.CancellationToken);

        // Assert
        var details = result.Value!;
        details.Kpi.Checkpoints.Select(c => c.Label).Should().Equal("Feb", "Apr", "Jun");
        details.Kpi.Reading.Checkpoint!.Label.Should().Be("Apr");
        details.Kpi.Reading.Health.Should().Be(KpiHealth.Unhealthy);

        details.CheckpointReadings.Should().HaveCount(3);
        details.CheckpointReadings[0].Measurement!.Value.Should().Be(13);
        details.CheckpointReadings[0].Reading.Health.Should().Be(KpiHealth.Healthy);
        details.CheckpointReadings[0].Reading.Trend.Should().Be(KpiTrend.Improving);
        details.CheckpointReadings[1].Measurement!.Value.Should().Be(14);
        details.CheckpointReadings[1].Reading.Health.Should().Be(KpiHealth.Unhealthy);
        details.CheckpointReadings[2].Measurement.Should().BeNull();
        details.CheckpointReadings[2].Reading.Health.Should().BeNull();
    }

    [Fact]
    public async Task Handle_ShouldReadTheLatestValueAgainstTheTarget_PastTheLastCheckpoint()
    {
        // Arrange
        var kpi = _harness.AddKpi();
        var now = _harness.DateTimeProvider.Now;
        kpi.ChangeCheckpointPlan([new KpiCheckpointValues(Jan1, "Start", 11, null)], EventActor.System, now);
        kpi.AddMeasurement(KpiTestHarness.Measurement(17, Jan1, new LocalDate(2026, 1, 31)), KpiTestHarness.Zone, EventActor.System, now);

        // Act
        var result = await CreateHandler().Handle(new GetKpiQuery(KpiTestHarness.Gadget.Key, _harness.SubjectId, kpi.Id), TestContext.Current.CancellationToken);

        // Assert
        var reading = result.Value!.Kpi.Reading;
        reading.Checkpoint.Should().BeNull();
        reading.Health.Should().Be(KpiHealth.AtRisk);
    }

    [Fact]
    public async Task Handle_ShouldBeNull_ForAKpiOnAnotherRecord()
    {
        // Arrange
        var elsewhere = _harness.AddKpi(subjectId: Guid.NewGuid());

        // Act
        var result = await CreateHandler().Handle(new GetKpiQuery(KpiTestHarness.Gadget.Key, _harness.SubjectId, elsewhere.Id), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeNull();
    }
}