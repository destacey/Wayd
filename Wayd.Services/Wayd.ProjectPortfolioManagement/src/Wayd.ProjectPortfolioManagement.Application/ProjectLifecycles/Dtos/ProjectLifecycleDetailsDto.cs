using Wayd.Common.Application.Dtos;
using Wayd.ProjectPortfolioManagement.Domain.Models;

namespace Wayd.ProjectPortfolioManagement.Application.ProjectLifecycles.Dtos;

/// <summary>A project lifecycle with its stages, as returned when reading a single lifecycle.</summary>
public sealed record ProjectLifecycleDetailsDto : IMapFrom<ProjectLifecycle>
{
    /// <summary>The lifecycle's id.</summary>
    public Guid Id { get; set; }
    /// <summary>The lifecycle's auto-generated numeric key, an alternate to <c>id</c>.</summary>
    public int Key { get; set; }
    /// <summary>The lifecycle's name, such as "Standard Waterfall".</summary>
    public required string Name { get; set; }
    /// <summary>The lifecycle's purpose and recommended use.</summary>
    public required string Description { get; set; }
    /// <summary>The lifecycle's state: Proposed, Active or Archived. Only an Active lifecycle can be assigned to a project.</summary>
    public required SimpleNavigationDto State { get; set; }
    /// <summary>The lifecycle's stages in <c>order</c>, first stage first.</summary>
    public required List<ProjectLifecycleStageDto> Stages { get; set; }

    public void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<ProjectLifecycle, ProjectLifecycleDetailsDto>()
            .Map(dest => dest.State, src => SimpleNavigationDto.FromEnum(src.State));
    }
}
