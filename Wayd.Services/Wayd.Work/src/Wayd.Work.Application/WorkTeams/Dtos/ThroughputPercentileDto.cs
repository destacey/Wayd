using Wayd.Work.Application.WorkItems.Dtos;

namespace Wayd.Work.Application.WorkTeams.Dtos;

/// <summary>How many work items a team finishes by the target date at one confidence level.</summary>
public sealed record ThroughputPercentileDto
{
    /// <summary>
    /// The share of trials, as a whole percent, that finished at least <c>workItems</c> work items.
    /// </summary>
    public required int Confidence { get; init; }

    /// <summary>The number of work items finished by the target date in at least <c>confidence</c> percent of trials.</summary>
    public required int WorkItems { get; init; }

    /// <summary>
    /// The backlog item that many items down, first-ranked first: work down to and including it
    /// is done at this confidence. Null when nothing is, or when the count runs past the backlog.
    /// </summary>
    public ForecastWorkItemDto? ThroughWorkItem { get; init; }
}
