using Wayd.Common.Application.Dtos;
using Wayd.Common.Extensions;

namespace Wayd.Planning.Application.Models;

/// <summary>A reference to a team or team of teams taking part in planning: its id, key and name, with its code and type.</summary>
public record PlanningTeamNavigationDto : NavigationDto, IMapFrom<PlanningTeam>
{
    /// <summary>The team's short code, unique across teams and teams of teams.</summary>
    public required string Code { get; set; }
    /// <summary>The kind of team, by display name: Team or Team of Teams.</summary>
    public required string Type { get; set; }

    public void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<PlanningTeam, PlanningTeamNavigationDto>()
            .Map(dest => dest.Type, src => src.Type.GetDisplayName());
    }

    public static PlanningTeamNavigationDto FromPlanningTeam(PlanningTeam team)
    {
        return new PlanningTeamNavigationDto()
        {
            Id = team.Id,
            Key = team.Key,
            Name = team.Name,
            Code = team.Code,
            Type = team.Type.GetDisplayName()
        };
    }
}
