using AwesomeAssertions;
using NodaTime;
using Wayd.Common.Application.Kpis.Queries;
using Wayd.Common.Application.Tests.Infrastructure;
using Wayd.Common.Domain.Events;

namespace Wayd.Common.Application.Tests.Sut.Kpis.Queries;

public sealed class GetKpiScorecardHistoryQueryHandlerTests
{
    private readonly KpiTestHarness _harness = new();

    private GetKpiScorecardHistoryQueryHandler CreateHandler() => new(_harness.Resolver(), _harness.DbContext);

    private GetKpiScorecardHistoryQuery Query(bool closed = false) => new(KpiTestHarness.Gadget.Key, _harness.SubjectId, closed);

    [Fact]
    public async Task Handle_ShouldReturnEveryValueOfEachActiveKpi_OldestFirst()
    {
        // Arrange
        var now = _harness.DateTimeProvider.Now;
        var kpi = _harness.AddKpi("Open");
        for (var month = 12; month >= 1; month--)
        {
            var start = new LocalDate(2025, month, 1);
            kpi.AddMeasurement(KpiTestHarness.Measurement(month, start, start.PlusMonths(1).PlusDays(-1)), KpiTestHarness.Zone, EventActor.System, now);
        }
        kpi.AddMeasurement(KpiTestHarness.Measurement(13, new LocalDate(2026, 1, 1), new LocalDate(2026, 1, 31)), KpiTestHarness.Zone, EventActor.System, now);
        _harness.AddKpi("Retired").Close(EventActor.System, now);
        _harness.AddKpi("Elsewhere", subjectId: Guid.NewGuid());

        // Act
        var result = await CreateHandler().Handle(Query(), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        var history = result.Value!.Should().ContainSingle().Subject;
        history.KpiId.Should().Be(kpi.Id);
        history.Values.Select(v => v.Value).Should().Equal(Enumerable.Range(1, 13).Select(v => (double)v));
    }

    [Fact]
    public async Task Handle_ShouldReturnTheClosedKpis_WhenAskedForThem()
    {
        // Arrange
        var now = _harness.DateTimeProvider.Now;
        _harness.AddKpi("Open");
        var retired = _harness.AddKpi("Retired");
        retired.Close(EventActor.System, now);

        // Act
        var result = await CreateHandler().Handle(Query(closed: true), TestContext.Current.CancellationToken);

        // Assert
        result.Value!.Should().ContainSingle().Which.KpiId.Should().Be(retired.Id);
    }

    [Fact]
    public async Task Handle_ShouldReturnNull_WhenTheRecordCannotBeRead()
    {
        // Arrange
        _harness.AddKpi();

        // Act
        var result = await CreateHandler()
            .Handle(new GetKpiScorecardHistoryQuery(KpiTestHarness.Gadget.Key, Guid.NewGuid()), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeNull();
    }
}
