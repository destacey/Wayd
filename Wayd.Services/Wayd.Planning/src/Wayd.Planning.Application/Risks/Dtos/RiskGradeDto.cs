namespace Wayd.Planning.Application.Risks.Dtos;

/// <summary>A grade a risk's impact, likelihood or exposure can have: Low, Medium or High. Returned by the risk grades lookup.</summary>
public sealed record RiskGradeDto
{
    /// <summary>The grade's numeric value: 1 Low, 2 Medium, 3 High.</summary>
    public int Id { get; set; }
    /// <summary>The grade's display name.</summary>
    public required string Name { get; set; }
    /// <summary>What the grade means; null, as the grades carry no description.</summary>
    public string? Description { get; set; }
    /// <summary>The position the grade is listed in, lowest first.</summary>
    public int Order { get; set; }
}
