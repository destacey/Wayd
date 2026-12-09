using Wayd.Common.Application.Dtos;
using Wayd.Common.Application.Requests.WorkManagement.Interfaces;

namespace Wayd.Work.Application.WorkTypes.Dtos;

/// <summary>A work type, such as User Story or Bug, and the level of the work type hierarchy it sits at.</summary>
public sealed record WorkTypeDto : IMapFrom<WorkType>, IWorkTypeDto
{
    /// <summary>The work type's id.</summary>
    public int Id { get; set; }

    /// <summary>
    /// The name of the work type.
    /// </summary>
    public required string Name { get; set; }

    /// <summary>
    /// The description of the work type.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// The work type level name.
    /// </summary>
    public required SimpleNavigationDto Level { get; set; }

    /// <summary>
    /// Indicates whether the work type is active.
    /// </summary>
    public bool IsActive { get; set; }

    public void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<WorkType, WorkTypeDto>()
            .Map(dest => dest.Level, src => SimpleNavigationDto.Create(src.LevelId, src.Level!.Name));
    }
}
