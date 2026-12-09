namespace Wayd.ProductManagement.Application.IncidentSeveritySets.Dtos;

/// <summary>One level of an incident severity scale, as listed within its scale.</summary>
public sealed class IncidentSeverityLevelDto
{
    /// <summary>The severity level's id.</summary>
    public Guid Id { get; set; }

    /// <summary>The level's display name, such as "SEV-1".</summary>
    public required string Name { get; set; }

    /// <summary>Position within the scale. Lower numbers are more severe and sort first.</summary>
    public int SortOrder { get; set; }

    /// <summary>Hex accent color (e.g. "#E07A4C").</summary>
    public required string Color { get; set; }
}

/// <summary>An incident severity scale and its levels, as returned by the severity scale list.</summary>
public sealed class IncidentSeveritySetDto
{
    /// <summary>The severity scale's id.</summary>
    public Guid Id { get; set; }

    /// <summary>The scale's display name.</summary>
    public required string Name { get; set; }

    /// <summary>What the scale is for. Null when none is recorded.</summary>
    public string? Description { get; set; }

    /// <summary>Whether Wayd seeded this scale. System scales cannot be renamed, edited, or deleted.</summary>
    public bool IsSystem { get; set; }

    /// <summary>Whether the scale is active and can be selected for new incidents.</summary>
    public bool IsActive { get; set; }

    /// <summary>Whether this is the organization's selected scale, the one new incidents draw their severity from. Exactly one scale is selected.</summary>
    public bool IsSelected { get; set; }

    /// <summary>The scale's levels, most severe (lowest <c>sortOrder</c>) first.</summary>
    public List<IncidentSeverityLevelDto> Levels { get; set; } = [];
}
