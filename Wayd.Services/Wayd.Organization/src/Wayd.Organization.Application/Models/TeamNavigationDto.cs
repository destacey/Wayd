using Mapster;
using Wayd.Common.Application.Dtos;

namespace Wayd.Organization.Application.Models;

/// <summary>A reference to a team or team of teams: its id, key and name, with its code and type.</summary>
public record TeamNavigationDto : NavigationDto, IMapFrom<BaseTeam>
{
    /// <summary>The team's short code, unique across teams and teams of teams.</summary>
    public required string Code { get; set; }
    /// <summary>The kind of team, by display name: Team or Team of Teams.</summary>
    public required string Type { get; set; }

    public void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<BaseTeam, TeamNavigationDto>()
            .Map(dest => dest.Code, src => src.Code.Value)
            .Map(dest => dest.Type, src => src.Type.GetDisplayName());
    }

    public static TeamNavigationDto FromBaseTeam(BaseTeam team)
    {
        return new TeamNavigationDto()
        {
            Id = team.Id,
            Key = team.Key,
            Name = team.Name,
            Code = team.Code.Value,
            Type = team.Type.GetDisplayName()
        };
    }
}
