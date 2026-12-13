using Wayd.Common.Domain.Enums;
using Wayd.Common.Domain.Kpis;

namespace Wayd.Work.Domain;

/// <summary>
/// The metrics Work computes for KPIs.
/// </summary>
/// <remarks>
/// Declared here rather than in Common so KPIs carry no Work vocabulary. The code is persisted on every KPI the metric
/// sources: <strong>never change it once shipped</strong>, or those KPIs lose their source.
/// </remarks>
public static class WorkKpiMetrics
{
    /// <summary>
    /// The subject type key of a team, as Organization registers it. Repeated here because Work does not reference
    /// Organization; a test checks the two agree.
    /// </summary>
    public const string TeamSubjectType = "organization.team";

    /// <summary>
    /// A team's cycle time: days from activated to done of its Requirement-tier items finished in the window, as the
    /// average or median the KPI's sampling names. A new KPI that names none takes the average of every item, as the
    /// cycle time report does by default.
    /// </summary>
    /// <remarks>
    /// Neither statistic of a trimmed sample can be rebuilt from per-period values, so it is measured over a window of
    /// its own: cumulative from an anchor date, or rolling over days.
    /// </remarks>
    public static readonly KpiMetricDescriptor TeamCycleTime = new(
        "work.team-cycle-time",
        "Cycle Time",
        "The number of days from activated to done of the team's stories and other requirement-level items finished in the window, by the dates their status changed: the average or median of the items, optionally leaving outliers out, as the cycle time report can.",
        "days",
        KpiTargetDirection.Decrease,
        KpiMetricKind.Duration,
        [TeamSubjectType],
        [KpiWindowKind.Cumulative, KpiWindowKind.Rolling],
        KpiMeasurementWindow.Rolling(90, KpiRollingUnit.Days),
        KpiSampling.AverageOfAll);

    /// <summary>Every Work metric, for registration.</summary>
    public static readonly KpiMetricDescriptor[] All = [TeamCycleTime];

    /// <summary>Registers the Work metrics with <see cref="KpiMetrics"/>. Idempotent.</summary>
    public static void Register() => KpiMetrics.Register(All);
}
