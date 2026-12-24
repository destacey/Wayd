using Wayd.Common.Application.Dtos;

namespace Wayd.Organization.Application.Teams.Dtos;

/// <summary>
/// A team or team of teams in the functional organization chart, with the units beneath it.
/// </summary>
public sealed record OrganizationalUnitDto
{
    /// <summary>The team's id.</summary>
    public Guid Id { get; init; }
    /// <summary>The team's numeric key, an alternate identifier.</summary>
    public int Key { get; init; }
    /// <summary>The team's display name.</summary>
    public required string Name { get; init; }
    /// <summary>The team's short code, unique across teams and teams of teams.</summary>
    public required string Code { get; init; }
    /// <summary>The kind of unit: Team or Team of Teams.</summary>
    public required SimpleNavigationDto Type { get; init; }
    /// <summary>How deep the unit sits in the chart: 0 for a top-level unit, 1 for one directly beneath it, and so on.</summary>
    public int Level { get; init; }
    /// <summary>The codes of the units from the top of the chart down to this one, joined by " -&gt; ".</summary>
    public required string Path { get; init; }
    /// <summary>The business organization accountable for the team on the chart's date, set or inherited; null while the business organizations feature is off.</summary>
    public TeamOwnerDto? Owner { get; init; }

    /// <summary>The units directly beneath this one, ordered by name, or null when it has none.</summary>
    public List<OrganizationalUnitDto>? Children { get; init; }
}
