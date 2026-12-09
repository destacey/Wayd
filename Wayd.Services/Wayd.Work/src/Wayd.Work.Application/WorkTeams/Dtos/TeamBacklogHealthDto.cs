using Wayd.Common.Application.Dtos;
using Wayd.Common.Domain.Enums.Organization;
using Wayd.Work.Domain.Models.BacklogHealth;

namespace Wayd.Work.Application.WorkTeams.Dtos;

/// <summary>
/// A team's backlog graded against a set of thresholds.
/// </summary>
public sealed record TeamBacklogHealthDto
{
    /// <summary>The team whose backlog was graded.</summary>
    public required WorkTeamNavigationDto Team { get; init; }

    /// <summary>
    /// The thresholds the backlog was graded against: the defaults, with any the caller overrode.
    /// </summary>
    public required BacklogHealthThresholds Thresholds { get; init; }

    /// <summary>
    /// Days of history, ending yesterday in <c>timeZone</c>, that throughput, cycle time and net flow were
    /// measured over.
    /// </summary>
    public int LookbackDays { get; init; }

    /// <summary>The first day of the history.</summary>
    public required LocalDate From { get; init; }

    /// <summary>The last day of the history, included: yesterday in <c>timeZone</c>.</summary>
    public required LocalDate To { get; init; }

    /// <summary>
    /// The IANA id of the time zone the history's days are counted in: that of the team's operating model in
    /// effect today, or the system time zone for a team that has none.
    /// </summary>
    public required string TimeZone { get; init; }

    /// <summary>
    /// The team's sizing method today, which every estimate in the report is in. A team that sizes by count has
    /// no estimates, so its estimate checks are not applicable.
    /// </summary>
    public SizingMethod SizingMethod { get; init; }

    /// <summary>How many open requirement-level work items are on the team's backlog.</summary>
    public int TotalWorkItems { get; init; }

    /// <summary>
    /// The sum of the open work items' estimates in <c>sizingMethod</c>; under Count, the number of items.
    /// </summary>
    public double TotalEstimate { get; init; }

    /// <summary>How many of the open backlog work items are in a Proposed status.</summary>
    public int ProposedWorkItems { get; init; }

    /// <summary>How many of the open backlog work items are in an Active status.</summary>
    public int ActiveWorkItems { get; init; }

    /// <summary>
    /// Backlog work items the team completed in the lookback window.
    /// </summary>
    public int ItemsCompleted { get; init; }

    /// <summary>
    /// Backlog work items created for the team in the lookback window and not since removed.
    /// </summary>
    public int ItemsCreated { get; init; }

    /// <summary>
    /// The completed work items the history needs before the checks that measure the team against its own past are graded.
    /// </summary>
    public int MinimumItemsCompleted { get; init; }

    /// <summary>
    /// The team's members, or null when the team is not known to the organization.
    /// </summary>
    public int? MemberCount { get; init; }

    /// <summary>
    /// The number of top-ranked work items the readiness checks looked at.
    /// </summary>
    public int ReadinessWindowWorkItems { get; init; }

    /// <summary>
    /// The cycle time, in days, an active work item is flagged beyond. Null without enough history.
    /// </summary>
    public double? AgingWipDays { get; init; }

    /// <summary>
    /// The estimate, in <c>sizingMethod</c>, a work item is flagged as oversized above. Null without
    /// enough history, or when the team sizes by count.
    /// </summary>
    public double? OversizedEstimate { get; init; }

    /// <summary>One result per backlog health check, in a fixed order.</summary>
    public List<BacklogHealthCheckDto> Checks { get; init; } = [];

    /// <summary>
    /// Every open backlog work item, first-ranked first.
    /// </summary>
    public List<BacklogHealthWorkItemDto> WorkItems { get; init; } = [];
}

/// <summary>The result of one backlog health check against a team's backlog.</summary>
public sealed record BacklogHealthCheckDto : IMapFrom<BacklogHealthCheckResult>
{
    /// <summary>
    /// The backlog health check this result is for, such as Runway, Net Flow, Stale or Aging WIP.
    /// </summary>
    public required SimpleNavigationDto Check { get; init; }

    /// <summary>
    /// Whether the check was graded: Assessed, Not Enough History or Not Applicable.
    /// </summary>
    public required SimpleNavigationDto Outcome { get; init; }

    /// <summary>
    /// The check's grade: Healthy, At Risk or Unhealthy; null when the check was not assessed.
    /// </summary>
    public SimpleNavigationDto? Grade { get; init; }

    /// <summary>
    /// Runway weeks, the Net Flow ratio or the WIP Load for those checks; for every other check, the
    /// percent (0 to 100) of the work items in scope that were flagged.
    /// </summary>
    public double? Value { get; init; }

    /// <summary>
    /// How many work items the check flagged; null for checks that measure the whole backlog rather than flag items
    /// (Runway, Net Flow, WIP Load), and when the check was not assessed.
    /// </summary>
    public int? Flagged { get; init; }

    /// <summary>
    /// How many work items the check looked at; null for checks that measure the whole backlog rather than flag items,
    /// and when the check was not assessed.
    /// </summary>
    public int? InScope { get; init; }

    public void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<BacklogHealthCheckResult, BacklogHealthCheckDto>()
            .Map(dest => dest.Check, src => SimpleNavigationDto.FromEnum(src.Check))
            .Map(dest => dest.Outcome, src => SimpleNavigationDto.FromEnum(src.Outcome))
            .Map(dest => dest.Grade, src => src.Grade.HasValue ? SimpleNavigationDto.FromEnum(src.Grade.Value) : null);
    }
}
