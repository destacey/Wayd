using Wayd.Common.Domain.Enums;
using Wayd.Common.Domain.Kpis;

namespace Wayd.Work.Domain;

/// <summary>
/// The Work metrics a KPI can be computed from, each over its entry in <see cref="WorkMetrics"/>.
/// </summary>
/// <remarks>
/// A metric's code is persisted on every KPI it sources: <strong>never change it once shipped</strong>, or those KPIs
/// lose their source. A Work metric missing here is shown only on teams' pages.
/// </remarks>
public static class WorkKpiMetrics
{
    /// <summary>
    /// <see cref="WorkMetrics.TeamCycleTime"/> as a KPI. Neither statistic of a trimmed sample can be rebuilt from
    /// per-period values, so it is measured over a window of its own: cumulative from an anchor date, or rolling over
    /// days.
    /// </summary>
    public static readonly KpiMetricDescriptor TeamCycleTime = new(
        WorkMetrics.TeamCycleTime,
        KpiTargetDirection.Decrease,
        [KpiWindowKind.Cumulative, KpiWindowKind.Rolling],
        KpiMeasurementWindow.Rolling(90, KpiRollingUnit.Days));

    /// <summary>Every Work KPI metric, for registration.</summary>
    public static readonly KpiMetricDescriptor[] All = [TeamCycleTime];

    /// <summary>Registers the Work KPI metrics with <see cref="KpiMetrics"/>, and so their metrics too. Idempotent.</summary>
    public static void Register() => KpiMetrics.Register(All);
}
