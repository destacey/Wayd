namespace Wayd.Work.Application.WorkItems.Dtos;

/// <summary>A dependency the forecast simulated, and how often it decided when its successor finished.</summary>
public sealed record ForecastDependencyInfluenceDto
{
    /// <summary>The work item the successor waits on.</summary>
    public required ForecastWorkItemDto Predecessor { get; init; }

    /// <summary>The work item that depends on the predecessor.</summary>
    public required ForecastWorkItemDto Successor { get; init; }

    /// <summary>
    /// The share of trials (0 to 1) in which waiting on the predecessor made the successor
    /// finish later than its own backlog position allowed. Null when the successor cannot be
    /// forecast.
    /// </summary>
    public double? ShareOfTrialsSettingFinish { get; init; }
}
