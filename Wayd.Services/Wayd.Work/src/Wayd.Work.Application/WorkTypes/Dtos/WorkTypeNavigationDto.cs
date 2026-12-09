using Wayd.Common.Application.Dtos;

namespace Wayd.Work.Application.WorkTypes.Dtos;

/// <summary>A compact reference to a work type, with its level and tier.</summary>
public sealed record WorkTypeNavigationDto : IMapFrom<WorkType>
{
    /// <summary>The work type's id.</summary>
    public int Id { get; set; }

    /// <summary>
    /// The name of the work type.
    /// </summary>
    public required string Name { get; set; }

    /// <summary>
    /// The work type level name.
    /// </summary>
    public required SimpleNavigationDto Level { get; set; }

    /// <summary>
    /// The work type tier.
    /// </summary>
    public required SimpleNavigationDto Tier { get; set; }

    public void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<WorkType, WorkTypeNavigationDto>()
            .Map(dest => dest.Level, src => SimpleNavigationDto.Create(src.LevelId, src.Level!.Name))
            .Map(dest => dest.Tier, src => SimpleNavigationDto.FromEnum(src.Level!.Tier));
    }
}
