using Mapster;
using Wayd.Organization.Application.Models;
using Wayd.Organization.Application.Teams.Dtos;
using Wayd.Organization.Application.TeamsOfTeams.Dtos;

namespace Wayd.Web.Api.Models.Planning.PlanningIntervals;

/// <summary>
/// A team or team of teams taking part in a planning interval.
/// </summary>
public class PlanningIntervalTeamResponse : IMapFrom<TeamListDto>, IMapFrom<TeamOfTeamsListDto>
{
    /// <summary>The team's or team of teams' id.</summary>
    public Guid Id { get; set; }

    /// <summary>The team's numeric key.</summary>
    public int Key { get; set; }

    /// <summary>
    /// The team's name.
    /// </summary>
    public string Name { get; set; } = default!;

    /// <summary>The team's short code.</summary>
    public string Code { get; set; } = default!;

    /// <summary>Whether this is a team or a team of teams.</summary>
    public string Type { get; set; } = default!;

    /// <summary>
    /// Whether the team is active.
    /// </summary>
    public bool IsActive { get; set; }

    /// <summary>The team of teams this team currently belongs to; null when it belongs to none.</summary>
    public TeamNavigationDto? TeamOfTeams { get; set; }

    public void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<TeamListDto, PlanningIntervalTeamResponse>();
        config.NewConfig<TeamOfTeamsListDto, PlanningIntervalTeamResponse>();
    }
}
