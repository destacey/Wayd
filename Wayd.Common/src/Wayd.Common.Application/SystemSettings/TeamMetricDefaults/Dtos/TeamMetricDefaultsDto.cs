using Wayd.Common.Domain.Enums.Organization;

namespace Wayd.Common.Application.SystemSettings.TeamMetricDefaults.Dtos;

/// <summary>
/// The organization's default team metric set for each methodology: what a team shows until it saves a set of its
/// own. Returned by the get team metric defaults endpoint.
/// </summary>
public sealed record TeamMetricDefaultsDto
{
    /// <summary>One entry per methodology, in the methodologies' order.</summary>
    public required IReadOnlyList<MethodologyMetricDefaultsDto> Methodologies { get; init; }
}

/// <summary>One methodology's default team metric set, and the metrics that apply to it but are left out.</summary>
public sealed record MethodologyMetricDefaultsDto
{
    /// <summary>The methodology.</summary>
    public required Methodology Methodology { get; init; }

    /// <summary>
    /// Whether the organization has chosen this methodology's default set; false while it is the one Wayd ships.
    /// </summary>
    public required bool IsCustomized { get; init; }

    /// <summary>
    /// Every metric that applies to teams of the methodology: those in the default set first, by position, then the
    /// rest by name.
    /// </summary>
    public required IReadOnlyList<TeamMetricDefaultsMetricDto> Metrics { get; init; }
}

/// <summary>A metric that applies to teams of a methodology, and its place in that methodology's default set.</summary>
public sealed record TeamMetricDefaultsMetricDto
{
    /// <summary>The metric's code, as the set is saved with.</summary>
    public required string Code { get; init; }

    /// <summary>What the metric is called.</summary>
    public required string Name { get; init; }

    /// <summary>What it measures and how.</summary>
    public required string Description { get; init; }

    /// <summary>
    /// Whether it applies only to teams of the methodology that have a reporting cadence; a team without one does not
    /// show it, in the default set or not.
    /// </summary>
    public required bool RequiresCadence { get; init; }

    /// <summary>Its position, from 1, in the default set; null when it is not in it.</summary>
    public int? Position { get; init; }
}
