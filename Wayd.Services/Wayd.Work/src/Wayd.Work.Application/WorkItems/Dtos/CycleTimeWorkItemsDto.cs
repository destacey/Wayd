namespace Wayd.Work.Application.WorkItems.Dtos;

/// <summary>
/// The Requirement-tier work items done from <c>from</c> to <c>to</c>, both whole days in <c>timeZone</c>, that a
/// cycle time report is drawn from.
/// </summary>
public sealed record CycleTimeWorkItemsDto
{
    /// <summary>The first day of the range.</summary>
    public required LocalDate From { get; init; }

    /// <summary>The last day of the range, included.</summary>
    public required LocalDate To { get; init; }

    /// <summary>
    /// The IANA id of the time zone the days are counted in: the team's operating model in effect on <c>to</c>
    /// for a team, and the system time zone for an employee or a team that has no operating model.
    /// </summary>
    public required string TimeZone { get; init; }

    /// <summary>The work items done in the range, ordered by stack rank.</summary>
    public List<WorkItemListDto> WorkItems { get; init; } = [];
}
