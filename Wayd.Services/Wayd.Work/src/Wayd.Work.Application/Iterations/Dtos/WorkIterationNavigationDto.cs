using Wayd.Common.Application.Dtos;
using Wayd.Work.Application.WorkTeams.Dtos;

namespace Wayd.Work.Application.Iterations.Dtos;

/// <summary>A compact reference to a sprint, with the team it belongs to.</summary>
public sealed record WorkIterationNavigationDto : NavigationDto, IMapFrom<Iteration>
{
    /// <summary>The team or team of teams the sprint belongs to; null when it belongs to none.</summary>
    public WorkTeamNavigationDto? Team { get; set; }

    public void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<Iteration, WorkIterationNavigationDto>()
            .Map(dest => dest.Id, src => src.Id)
            .Map(dest => dest.Key, src => src.Key)
            .Map(dest => dest.Name, src => src.Name)
            .Map(dest => dest.Team, src => src.Team);
    }
}
