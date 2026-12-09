using Wayd.Common.Application.Dtos;
using Wayd.Work.Application.WorkItems.Dtos;

namespace Wayd.Web.Api.Models.Planning.PlanningIntervals;

/// <summary>
/// Planning interval metrics aggregated across the sprints mapped to every iteration. Per-iteration breakdowns
/// come from the iteration metrics endpoint.
/// </summary>
public sealed record PlanningIntervalMetricsResponse
{
    /// <summary>The planning interval's id.</summary>
    public Guid PlanningIntervalId { get; init; }

    /// <summary>The planning interval's numeric key.</summary>
    public int PlanningIntervalKey { get; init; }

    /// <summary>The planning interval's name.</summary>
    public required string PlanningIntervalName { get; init; }

    /// <summary>Teams with at least one sprint mapped to an iteration of the interval; Kanban teams are not counted.</summary>
    public int TeamCount { get; init; }

    /// <summary>Distinct sprints mapped to the interval's iterations; a sprint mapped to two iterations counts once.</summary>
    public int SprintCount { get; init; }

    /// <summary>Cycle-time rollup across every sprint in every iteration of this PI.</summary>
    public required CycleTimeSummary CycleTime { get; init; }

    /// <summary>One entry per team with a mapped sprint, ordered by team name; empty when no sprint is mapped.</summary>
    public required IReadOnlyList<PlanningIntervalTeamMetrics> TeamMetrics { get; init; }
}

/// <summary>
/// Per-team rollup for a Planning Interval. Cycle time is averaged across all
/// of the team's sprints mapped to any iteration in the PI; predictability
/// matches the value returned by the predictability endpoint.
/// </summary>
public sealed record PlanningIntervalTeamMetrics
{
    /// <summary>The team the metrics are for.</summary>
    public required NavigationDto Team { get; init; }

    /// <summary>The team's short code, such as "CORE".</summary>
    public required string TeamCode { get; init; }

    /// <summary>
    /// Percentage, 0 to 100, of the team's committed (non-stretch) objectives met: completed objectives, stretch
    /// ones included, over committed ones, capped at 100. Null before the interval starts or when the team has no
    /// objectives in it.
    /// </summary>
    public double? Predictability { get; init; }

    /// <summary>Count of non-stretch (committed) objectives for this team in the PI.</summary>
    public int RegularObjectivesCount { get; init; }

    /// <summary>Count of stretch objectives for this team in the PI.</summary>
    public int StretchObjectivesCount { get; init; }

    /// <summary>Count of this team's objectives in the PI with status Completed, stretch ones included.</summary>
    public int CompletedObjectivesCount { get; init; }

    /// <summary>Cycle-time rollup across the team's sprints mapped to the PI's iterations.</summary>
    public required CycleTimeSummary CycleTime { get; init; }

    /// <summary>The team's sprints mapped to the PI's iterations.</summary>
    public int SprintCount { get; init; }
}
