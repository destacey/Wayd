namespace Wayd.Common.Application.HealthChecks.Dtos;

/// <summary>
/// One of the health statuses a health check can report: Healthy, At Risk or Unhealthy. Returned by the health statuses
/// lookup.
/// </summary>
public sealed record HealthStatusDto
{
    /// <summary>Numeric code of the status: 1 Healthy, 2 At Risk, 3 Unhealthy.</summary>
    public int Id { get; set; }

    /// <summary>Display name of the status.</summary>
    public required string Name { get; set; }

    /// <summary>What the status means; null when none is defined.</summary>
    public string? Description { get; set; }

    /// <summary>Position of the status for sorting, from healthiest to least healthy.</summary>
    public int Order { get; set; }
}
