using Wayd.ProjectPortfolioManagement.Domain.Models;

namespace Wayd.ProjectPortfolioManagement.Application.ProjectTasks.Dtos;

/// <summary>
/// Navigation DTO for a project task.
/// </summary>
public sealed record ProjectTaskNavigationDto : IMapFrom<ProjectTask>
{
    /// <summary>The task's id.</summary>
    public Guid Id { get; set; }
    /// <summary>The task's key in the form {ProjectKey}-{Number}, such as "APOLLO-1".</summary>
    public required string Key { get; set; }
    /// <summary>The task's name.</summary>
    public required string Name { get; set; }

    public void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<ProjectTask, ProjectTaskNavigationDto>()
            .Map(dest => dest.Key, src => src.Key.Value);
    }
}
