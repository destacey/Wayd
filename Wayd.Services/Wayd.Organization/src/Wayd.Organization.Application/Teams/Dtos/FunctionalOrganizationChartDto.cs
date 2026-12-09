using NodaTime;

namespace Wayd.Organization.Application.Teams.Dtos;

/// <summary>The functional organization chart: every team and team of teams active on a date, nested under the team of teams each belongs to on that date.</summary>
public sealed record FunctionalOrganizationChartDto
{
    /// <summary>The calendar date the chart describes; today in the system time zone when none was asked for.</summary>
    public required LocalDate AsOfDate { get; init; }
    /// <summary>The top-level units, those belonging to no team of teams on the date, ordered by name. Empty when no team is active.</summary>
    public List<OrganizationalUnitDto> Organization { get; init; } = [];
    /// <summary>How many units the chart holds, at every level.</summary>
    public int Total { get; init; }
    /// <summary>The deepest <c>level</c> in the chart: 0 when every unit is top-level or there are none.</summary>
    public int MaxDepth { get; init; }
}
