using Wayd.Common.Application.Dtos;

namespace Wayd.Work.Application.WorkItems.Dtos;

/// <summary>A dependency the forecast left out, and why.</summary>
public sealed record ForecastDependencyLinkDto
{
    /// <summary>The work item the successor depends on.</summary>
    public required ForecastWorkItemDto Predecessor { get; init; }

    /// <summary>The work item that depends on the predecessor.</summary>
    public required ForecastWorkItemDto Successor { get; init; }

    /// <summary>
    /// Why the forecast left the dependency out: Closes a Cycle or Predecessor Removed.
    /// </summary>
    public required SimpleNavigationDto Reason { get; init; }
}
