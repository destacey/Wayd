namespace Wayd.Common.Application.Search.Dtos;

/// <summary>Results of a global search, grouped by kind of record. Returned by the global search endpoint.</summary>
public sealed record GlobalSearchResultDto
{
    /// <summary>One group of matches per kind of record searched, such as teams or employees.</summary>
    public required IReadOnlyList<GlobalSearchCategoryDto> Categories { get; init; }
}

/// <summary>The matches of one kind of record in a global search.</summary>
public sealed record GlobalSearchCategoryDto
{
    /// <summary>Display name of the category, such as Teams or PI Iterations.</summary>
    public required string Name { get; init; }

    /// <summary>Stable identifier of the category, such as teams or pi-iterations.</summary>
    public required string Slug { get; init; }

    /// <summary>The first matches, up to the requested maximum per category.</summary>
    public required IReadOnlyList<GlobalSearchResultItemDto> Items { get; init; }

    /// <summary>Number of matches in the category, which can exceed the number of <c>items</c> returned.</summary>
    public required int TotalCount { get; init; }
}

/// <summary>One record matching a global search.</summary>
public sealed record GlobalSearchResultItemDto
{
    /// <summary>The matched record's name.</summary>
    public required string Title { get; init; }

    /// <summary>
    /// Context for the match, such as the planning interval an iteration belongs to; null when there is none.
    /// </summary>
    public string? Subtitle { get; init; }

    /// <summary>
    /// The record's key, used with <c>entityType</c> to link to it; a numeric key or a code, depending on the type.
    /// </summary>
    public required string Key { get; init; }

    /// <summary>Type of the matched record, such as Team, TeamOfTeams or PlanningIntervalIteration.</summary>
    public required string EntityType { get; init; }

    /// <summary>
    /// A second key needed to link to some records, such as the key of the planning interval an iteration belongs to;
    /// null when not needed.
    /// </summary>
    public string? AuxKey { get; init; }
}
