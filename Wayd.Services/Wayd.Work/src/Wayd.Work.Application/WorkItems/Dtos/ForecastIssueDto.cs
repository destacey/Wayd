using Wayd.Common.Application.Dtos;

namespace Wayd.Work.Application.WorkItems.Dtos;

/// <summary>A work item the forecast could not forecast, and why.</summary>
public sealed record ForecastIssueDto
{
    /// <summary>The work item that could not be forecast.</summary>
    public required ForecastWorkItemDto WorkItem { get; init; }

    /// <summary>
    /// Why the work item could not be forecast: No Team, Not a Backlog Item or Not Enough History.
    /// </summary>
    public required SimpleNavigationDto Type { get; init; }
}
