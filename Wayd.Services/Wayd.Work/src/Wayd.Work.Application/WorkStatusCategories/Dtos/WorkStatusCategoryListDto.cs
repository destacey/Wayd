namespace Wayd.Work.Application.WorkStatusCategories.Dtos;

/// <summary>A status category every workflow status falls in: Proposed, Active, Done or Removed.</summary>
public sealed record WorkStatusCategoryListDto
{
    /// <summary>The status category's numeric code.</summary>
    public int Id { get; set; }

    /// <summary>The status category's name.</summary>
    public required string Name { get; set; }

    /// <summary>What a status in the category means; null when it has no description.</summary>
    public string? Description { get; set; }

    /// <summary>The category's position in the work lifecycle; categories sort by it in ascending order.</summary>
    public int Order { get; set; }
}
