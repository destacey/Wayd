using Wayd.Common.Application.Dtos;

namespace Wayd.Work.Application.WorkTeams.Dtos;

/// <summary>A compact reference to a team or team of teams, with its code and type.</summary>
public record WorkTeamNavigationDto : NavigationDto, IMapFrom<WorkTeam>
{
    /// <summary>The team's short code, unique across teams and teams of teams.</summary>
    public required string Code { get; set; }

    /// <summary>The team's type by display name: Team or Team of Teams.</summary>
    public required string Type { get; set; }

    public void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<WorkTeam, WorkTeamNavigationDto>()
            .Map(dest => dest.Id, src => src.Id)
            .Map(dest => dest.Key, src => src.Key)
            .Map(dest => dest.Name, src => src.Name)
            .Map(dest => dest.Code, src => src.Code.Value)
            .Map(dest => dest.Type, src => src.Type.GetDisplayName());
    }
}