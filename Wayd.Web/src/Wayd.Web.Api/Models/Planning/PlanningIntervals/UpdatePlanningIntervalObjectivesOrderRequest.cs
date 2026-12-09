namespace Wayd.Web.Api.Models.Planning.PlanningIntervals;

/// <summary>
/// New sort positions for some of a planning interval's objectives; objectives not named keep their order.
/// </summary>
public sealed record UpdatePlanningIntervalObjectivesOrderRequest
{
    /// <summary>The planning interval's id; must match the interval id in the path.</summary>
    public Guid PlanningIntervalId { get; set; }

    /// <summary>
    /// Maps each objective's id to its new sort position, or to null to clear it. Every objective named must
    /// belong to the interval, or nothing changes.
    /// </summary>
    public Dictionary<Guid, int?> Objectives { get; set; } = [];
}