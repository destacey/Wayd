namespace Wayd.Work.Application.WorkTypeTiers.Dtos;

/// <summary>
/// A tier of the work type hierarchy that work type levels belong to: Portfolio, Requirement, Task or Other.
/// </summary>
public sealed record WorkTypeTierDto
{
    /// <summary>The tier's numeric code.</summary>
    public int Id { get; set; }

    /// <summary>The tier's name.</summary>
    public required string Name { get; set; }

    /// <summary>What work in the tier is; null when it has no description.</summary>
    public string? Description { get; set; }

    /// <summary>The tier's position in the hierarchy; tiers sort by it in ascending order.</summary>
    public int Order { get; set; }
}
