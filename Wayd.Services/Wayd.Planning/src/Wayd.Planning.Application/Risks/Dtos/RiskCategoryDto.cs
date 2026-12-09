namespace Wayd.Planning.Application.Risks.Dtos;

/// <summary>A ROAM category a risk can be placed in: Resolved, Owned, Accepted or Mitigated. Returned by the risk categories lookup.</summary>
public sealed record RiskCategoryDto
{
    /// <summary>The category's numeric value: 1 Resolved, 2 Owned, 3 Accepted, 4 Mitigated.</summary>
    public int Id { get; set; }
    /// <summary>The category's display name.</summary>
    public required string Name { get; set; }
    /// <summary>What placing a risk in the category means.</summary>
    public string? Description { get; set; }
    /// <summary>The position the category is listed in, lowest first.</summary>
    public int Order { get; set; }
}
