using Wayd.Common.Application.Dtos;
using Wayd.ProjectPortfolioManagement.Domain.Models;

namespace Wayd.ProjectPortfolioManagement.Application.ProjectLifecycles.Dtos;

/// <summary>A project lifecycle as a row in the lifecycle list.</summary>
public sealed record ProjectLifecycleListDto : IMapFrom<ProjectLifecycle>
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
    /// <summary>How many stages the lifecycle defines.</summary>
    public int StageCount { get; set; }

    public void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<ProjectLifecycle, ProjectLifecycleListDto>()
            .Map(dest => dest.State, src => SimpleNavigationDto.FromEnum(src.State))
            .Map(dest => dest.StageCount, src => src.Stages.Count);
    }
}
