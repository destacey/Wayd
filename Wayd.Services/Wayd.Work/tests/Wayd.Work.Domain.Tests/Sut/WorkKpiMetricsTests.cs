using Wayd.Common.Domain.Enums;
using Wayd.Common.Domain.Kpis;
using Wayd.Common.Domain.Metrics;
using Wayd.Work.Domain;

namespace Wayd.Work.Domain.Tests.Sut;

/// <summary>
/// Pins that cycle time is the only Work metric computed as a KPI, with the code, windows, direction and sampling that
/// persisted KPIs rely on, and that the metrics only pages show are refused as a KPI's source.
/// </summary>
public sealed class WorkKpiMetricsTests
{
    public WorkKpiMetricsTests()
    {
        WorkMetrics.Register();
        WorkKpiMetrics.Register();
    }

    [Fact]
    public void KpiMetrics_ShouldBeCycleTimeAlone_WithTheCodeWindowsAndDirectionPersistedKpisRelyOn()
    {
        // Act
        var kpiMetrics = KpiMetrics.For(WorkMetrics.TeamSubjectType);

        // Assert
        kpiMetrics.Should().Equal(WorkKpiMetrics.TeamCycleTime);
        var cycleTime = WorkKpiMetrics.TeamCycleTime;
        cycleTime.Metric.Should().BeSameAs(WorkMetrics.TeamCycleTime);
        cycleTime.Code.Should().Be("work.team-cycle-time");
        cycleTime.Unit.Should().Be("days");
        cycleTime.Direction.Should().Be(KpiTargetDirection.Decrease);
        cycleTime.Kind.Should().Be(KpiMetricKind.Duration);
        cycleTime.SupportedWindows.Should().BeEquivalentTo([KpiWindowKind.Cumulative, KpiWindowKind.Rolling]);
        cycleTime.DefaultWindow.Should().Be(KpiMeasurementWindow.Rolling(90, KpiRollingUnit.Days));
        cycleTime.DefaultSampling.Should().Be(KpiSampling.AverageOfAll);
    }

    [Theory]
    [InlineData("work.team-velocity")]
    [InlineData("work.team-throughput")]
    [InlineData("work.team-work-in-progress")]
    [InlineData("work.team-predictability")]
    [InlineData("work.team-say-do")]
    [InlineData("work.team-oldest-item-age")]
    public void KpiMetrics_ShouldRefuseAMetricShownOnlyOnPages(string code)
    {
        // Act
        var result = KpiMetrics.Resolve(code);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(KpiErrors.MetricNotComputableAsKpi(MetricCatalogue.Resolve(code).Value.Name));
    }
}
