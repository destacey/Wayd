namespace Wayd.Planning.Application.PlanningIntervals.Dtos;

/// <summary>A category a planning interval iteration can have: Development, or IP (innovation and planning). Returned by the iteration categories lookup.</summary>
public sealed record PlanningIntervalIterationCategoryDto
{
    /// <summary>The category's numeric value: 1 for Development, 2 for IP.</summary>
    public int Id { get; set; }
    /// <summary>The category's display name.</summary>
    public required string Name { get; set; }
    /// <summary>What the category is for.</summary>
    public string? Description { get; set; }
    /// <summary>The position the category is listed in, lowest first.</summary>
    public int Order { get; set; }
}
