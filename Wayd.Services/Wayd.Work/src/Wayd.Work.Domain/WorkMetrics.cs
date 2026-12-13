using Wayd.Common.Domain.Enums.Organization;
using Wayd.Common.Domain.Kpis;
using Wayd.Common.Domain.Metrics;

namespace Wayd.Work.Domain;

/// <summary>
/// The metrics Work calculates over a team's work items, for teams' pages and, where <see cref="WorkKpiMetrics"/>
/// says so, for KPIs.
/// </summary>
/// <remarks>
/// Declared here rather than in Common so the catalogue carries no Work vocabulary. A code is persisted wherever the
/// metric is chosen: <strong>never change one once shipped</strong>.
/// <para>
/// The team rules are the default sets Wayd ships for each methodology. Scrum: velocity, predictability, say/do,
/// cycle time. Kanban: work in progress, throughput, cycle time, oldest item age, then velocity when the team has a
/// reporting cadence.
/// </para>
/// </remarks>
public static class WorkMetrics
{
    /// <summary>
    /// The subject type key of a team, as Organization registers it. Repeated here because Work does not reference
    /// Organization; a test checks the two agree.
    /// </summary>
    public const string TeamSubjectType = "organization.team";

    /// <summary>
    /// A team's velocity: the work completed in each of its recent periods, averaged. A Scrum team's periods are its
    /// sprints; a Kanban team has velocity only with a reporting cadence, whose periods are its own.
    /// </summary>
    public static readonly MetricDescriptor TeamVelocity = new(
        "work.team-velocity",
        "Velocity",
        "The work the team completed in each of its recent sprints, or for a Kanban team each period of its reporting cadence, averaged over the window: in story points or another estimate as the team's sizing method says, or in items when it sizes by count.",
        KpiMetricKind.Count,
        MetricUnit.Sizing,
        [TeamSubjectType],
        [
            new TeamMetricRule(Methodology.Scrum, DefaultPosition: 1),
            new TeamMetricRule(Methodology.Kanban, RequiresCadence: true, DefaultPosition: 5),
        ],
        window: MetricWindowSetting.SprintWindow);

    /// <summary>A Scrum team's predictability: what it completed in each recent sprint over what it committed to, up to 100%.</summary>
    public static readonly MetricDescriptor TeamPredictability = new(
        "work.team-predictability",
        "Predictability",
        "The work the team completed in each of its recent sprints, over the work it committed to at the sprint's start, up to 100%, averaged over the window.",
        KpiMetricKind.Ratio,
        MetricUnit.None,
        [TeamSubjectType],
        [new TeamMetricRule(Methodology.Scrum, DefaultPosition: 2)],
        window: MetricWindowSetting.SprintWindow);

    /// <summary>A Scrum team's say/do: how much of what it committed to in each recent sprint it completed.</summary>
    public static readonly MetricDescriptor TeamSayDo = new(
        "work.team-say-do",
        "Say/Do",
        "Of the work the team committed to at the start of each of its recent sprints, the share it completed in the sprint, averaged over the window.",
        KpiMetricKind.Ratio,
        MetricUnit.None,
        [TeamSubjectType],
        [new TeamMetricRule(Methodology.Scrum, DefaultPosition: 3)],
        window: MetricWindowSetting.SprintWindow);

    /// <summary>
    /// A team's cycle time: days from activated to done of its Requirement-tier items finished in the window, as the
    /// average or median its sampling names. Until one is chosen, the average of every item, as the cycle time report
    /// does by default.
    /// </summary>
    public static readonly MetricDescriptor TeamCycleTime = new(
        "work.team-cycle-time",
        "Cycle Time",
        "The number of days from activated to done of the team's stories and other requirement-level items finished in the window, by the dates their status changed: the average or median of the items, optionally leaving outliers out, as the cycle time report can.",
        KpiMetricKind.Duration,
        MetricUnit.Fixed("days"),
        [TeamSubjectType],
        [
            new TeamMetricRule(Methodology.Scrum, DefaultPosition: 4),
            new TeamMetricRule(Methodology.Kanban, DefaultPosition: 3),
        ],
        KpiSampling.AverageOfAll,
        MetricWindowSetting.Days(90));

    /// <summary>A team's throughput: the Requirement-tier items it finished in the window.</summary>
    public static readonly MetricDescriptor TeamThroughput = new(
        "work.team-throughput",
        "Throughput",
        "The team's stories and other requirement-level items finished in the window, by their done dates: in story points or another estimate as the team's sizing method says, or in items when it sizes by count.",
        KpiMetricKind.Count,
        MetricUnit.Sizing,
        [TeamSubjectType],
        [
            new TeamMetricRule(Methodology.Scrum),
            new TeamMetricRule(Methodology.Kanban, DefaultPosition: 2),
        ],
        window: MetricWindowSetting.Days(14));

    /// <summary>A team's work in progress: its Requirement-tier items in progress now.</summary>
    public static readonly MetricDescriptor TeamWorkInProgress = new(
        "work.team-work-in-progress",
        "Work in Progress",
        "The team's stories and other requirement-level items in progress now: in story points or another estimate as the team's sizing method says, or in items when it sizes by count.",
        KpiMetricKind.Count,
        MetricUnit.Sizing,
        [TeamSubjectType],
        [
            new TeamMetricRule(Methodology.Scrum),
            new TeamMetricRule(Methodology.Kanban, DefaultPosition: 1),
        ]);

    /// <summary>A team's oldest item age: how long its longest-running item in progress has been in progress.</summary>
    public static readonly MetricDescriptor TeamOldestItemAge = new(
        "work.team-oldest-item-age",
        "Oldest Item Age",
        "The number of days since the team's longest-running story or other requirement-level item in progress now was activated.",
        KpiMetricKind.Duration,
        MetricUnit.Fixed("days"),
        [TeamSubjectType],
        [
            new TeamMetricRule(Methodology.Scrum),
            new TeamMetricRule(Methodology.Kanban, DefaultPosition: 4),
        ]);

    /// <summary>Every Work metric, for registration.</summary>
    public static readonly MetricDescriptor[] All =
        [TeamVelocity, TeamPredictability, TeamSayDo, TeamCycleTime, TeamThroughput, TeamWorkInProgress, TeamOldestItemAge];

    /// <summary>Registers the Work metrics with <see cref="MetricCatalogue"/>. Idempotent.</summary>
    public static void Register() => MetricCatalogue.Register(All);
}
