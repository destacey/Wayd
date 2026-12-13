using Moq;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.Kpis;
using Wayd.Common.Application.Kpis.Queries;
using Wayd.Common.Domain.Enums;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Kpis;
using Wayd.Infrastructure.IntegrationTests.Infrastructure;

namespace Wayd.Infrastructure.IntegrationTests.Sut.Kpis;

/// <summary>
/// The scorecard history query against real SQL Server: every value is read per KPI, oldest first, inside one
/// projection, which in-memory fakes run as plain LINQ and so cannot show translates.
/// </summary>
[Collection(nameof(SqlServerTestCollection))]
public sealed class GetKpiScorecardHistoryQueryIntegrationTests(SqlServerDbContextFixture fixture)
{
    private const string GadgetType = "test.kpi-history.gadget";
    private static readonly KpiSubjectTypeDescriptor Gadget = new(GadgetType, "Gadget", "Gadget");
    private static readonly Instant Timestamp = Instant.FromUtc(2026, 11, 16, 9, 30);

    static GetKpiScorecardHistoryQueryIntegrationTests()
    {
        KpiSubjectTypes.Register(Gadget);
    }

    [Fact]
    public async Task Handle_ShouldReadEveryValueOfEachKpi_OldestFirst()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var subjectId = Guid.CreateVersion7();
        Guid monthlyId, openBugsId;
        await using (var seed = fixture.CreateContext())
        {
            var goal = new KpiGoal(KpiTargetDirection.Increase, new KpiBaseline(10, null), KpiTarget.Absolute(20), null);
            var monthly = Kpi.Create(GadgetType, subjectId, new KpiDefinition("Monthly", null, null, null, null, KpiExpressedAs.Value, goal), 0, EventActor.System, Timestamp).Value;
            for (var month = 14; month >= 0; month--)
            {
                var start = new LocalDate(2025, 1, 1).PlusMonths(month);
                monthly.AddMeasurement(new KpiMeasurementInput(month, KpiMeasurementTime.ForPeriod(new KpiPeriod(start, start.PlusMonths(1).PlusDays(-1))),
                    null, null, start, null, KpiMeasurementSource.Manual, null, null), DateTimeZone.Utc, EventActor.System, Timestamp);
            }

            // Three readings on one day: only the moment orders them, so the query must order by it in SQL.
            var openBugs = Kpi.Create(GadgetType, subjectId,
                new KpiDefinition("Open bugs", null, null, null, null, KpiExpressedAs.Value, goal, KpiMeasurementWindow.PointInTime), 1, EventActor.System, Timestamp).Value;
            foreach (var (hour, value) in new[] { (17, 14d), (9, 12d), (13, 13d) })
            {
                var at = Instant.FromUtc(2026, 3, 6, hour, 0);
                openBugs.AddMeasurement(new KpiMeasurementInput(value, KpiMeasurementTime.AtMoment(at), null, null, new LocalDate(2026, 3, 6), null,
                    KpiMeasurementSource.Manual, null, null), DateTimeZone.Utc, EventActor.System, Timestamp);
            }

            seed.Kpis.AddRange(monthly, openBugs);
            await seed.SaveChangesAsync(cancellationToken);
            (monthlyId, openBugsId) = (monthly.Id, openBugs.Id);
        }

        var subjectType = new Mock<IKpiSubjectType>();
        subjectType.Setup(t => t.SubjectType).Returns(GadgetType);
        subjectType.Setup(t => t.Resolve(subjectId, It.IsAny<CancellationToken>())).ReturnsAsync(new KpiSubjectAccess("Gadget One", null, false));
        var resolver = new KpiSubjectAccessResolver([subjectType.Object], new Mock<ICurrentPrincipal>().Object);

        await using var context = fixture.CreateContext();
        var handler = new GetKpiScorecardHistoryQueryHandler(resolver, context);

        // Act
        var result = await handler.Handle(new GetKpiScorecardHistoryQuery(GadgetType, subjectId), cancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        var history = result.Value!.ToDictionary(h => h.KpiId, h => h.Values);
        history[monthlyId].Select(p => p.Value).Should().Equal(Enumerable.Range(0, 15).Select(v => (double)v));
        history[openBugsId].Select(p => p.Value).Should().Equal(12, 13, 14);
    }
}
