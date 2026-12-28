using Wayd.Common.Domain.Enums.Organization;

namespace Wayd.Work.Application.WorkItems.Dtos;

/// <summary>
/// What a sprint committed to and what became of it, in totals only: the figures of its scope report
/// (<see cref="SprintScopeDto"/>) without the work items behind them. A sprint that has not ended is measured up
/// to now, and one that has not reached its commitment point has no scope yet.
/// </summary>
public sealed record SprintScopeSummaryDto
{
    /// <summary>The sprint the scope is of.</summary>
    public Guid SprintId { get; init; }

    /// <summary>
    /// The estimate the totals are measured in: its team's sizing method on the sprint's planned start, or
    /// Count for a sprint with no team. Under Count every estimate equals its item count.
    /// </summary>
    public SizingMethod SizingMethod { get; init; }

    /// <summary>The commitment point: what was in the sprint here is committed.</summary>
    public Instant EffectiveStart { get; init; }

    /// <summary>Whether the effective start is the team's recorded start rather than the default.</summary>
    public bool StartIsActual { get; init; }

    /// <summary>The effective end: what is in the sprint here is completed or carried over.</summary>
    public Instant EffectiveEnd { get; init; }

    /// <summary>Whether the effective end is the team's recorded completion rather than the default.</summary>
    public bool EndIsActual { get; init; }

    /// <summary>
    /// The start of the sprint's last day. Unfinished work moved to the team's next sprint from here on is
    /// carried over; before it, descoped.
    /// </summary>
    public Instant LastDay { get; init; }

    /// <summary>The IANA zone the sprint's days are counted in.</summary>
    public required string TimeZone { get; init; }

    /// <summary>
    /// Whether the sprint has a team. A sprint with none is counted in the system time zone and default grace
    /// period, by item count.
    /// </summary>
    public bool HasTeam { get; init; }

    /// <summary>
    /// Whether the history of a workspace holding the sprint's work has not yet been read through to the end.
    /// The figures are then unreliable, and a full sync completes them.
    /// </summary>
    public bool HistoryIncomplete { get; init; }

    /// <summary>The sprint's requirement-tier work items summed by category.</summary>
    public required SprintScopeTotalsDto Totals { get; init; }

    /// <summary>
    /// The ideal burn-down from the commitment point to the effective end, which the sprint's health measures
    /// progress against: falling only on the days the team works. The same line as the sprint burn's.
    /// </summary>
    public required List<SprintIdealPointDto> Ideal { get; init; }
}
