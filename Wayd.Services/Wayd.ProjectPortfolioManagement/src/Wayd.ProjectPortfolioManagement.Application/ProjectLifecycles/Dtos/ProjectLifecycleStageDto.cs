using Wayd.ProjectPortfolioManagement.Domain.Models;

namespace Wayd.ProjectPortfolioManagement.Application.ProjectLifecycles.Dtos;

/// <summary>One stage of a project lifecycle, the template a project's stages are created from.</summary>
public sealed record ProjectLifecycleStageDto : IMapFrom<ProjectLifecycleStage>
{
    /// <summary>The lifecycle stage's id.</summary>
    public Guid Id { get; set; }
    /// <summary>The stage's name, such as "Planning" or "Execution".</summary>
    public required string Name { get; set; }
    /// <summary>The stage's purpose and expected activities.</summary>
    public required string Description { get; set; }
    /// <summary>The stage's position within the lifecycle, starting at 1.</summary>
    public int Order { get; set; }
}
