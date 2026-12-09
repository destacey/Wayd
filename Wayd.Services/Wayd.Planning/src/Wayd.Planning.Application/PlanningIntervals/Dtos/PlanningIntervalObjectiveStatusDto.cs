namespace Wayd.Planning.Application.PlanningIntervals.Dtos;

/// <summary>A status a planning interval objective can have. Returned by the objective statuses lookup.</summary>
public sealed record PlanningIntervalObjectiveStatusDto
{
    /// <summary>The status's numeric value: 1 Not Started, 2 In Progress, 3 Completed, 4 Canceled, 5 Missed.</summary>
    public int Id { get; set; }
    /// <summary>The status's display name.</summary>
    public required string Name { get; set; }
    /// <summary>What the status means.</summary>
    public string? Description { get; set; }
    /// <summary>The position the status is listed in, lowest first.</summary>
    public int Order { get; set; }
}
