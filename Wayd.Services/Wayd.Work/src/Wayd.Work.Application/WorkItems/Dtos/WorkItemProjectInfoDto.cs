using Wayd.Work.Application.WorkProjects.Dtos;

namespace Wayd.Work.Application.WorkItems.Dtos;

/// <summary>
/// Where a work item's project comes from: the project set on it and the one it inherits from its parent.
/// </summary>
public class WorkItemProjectInfoDto : IMapFrom<WorkItem>
{
    /// <summary>The work item's id.</summary>
    public Guid Id { get; set; }

    /// <summary>The work item's key: its workspace key and number, such as <c>ABC-123</c>.</summary>
    public required string Key { get; set; }

    /// <summary>Whether the work item has a parent in the work item hierarchy.</summary>
    public bool HasParent { get; set; }

    /// <summary>
    /// The project set on the work item itself; null when none is, and the work item inherits <c>parentProject</c> if
    /// it has one.
    /// </summary>
    public WorkProjectNavigationDto? Project { get; set; }

    /// <summary>The project the work item inherits from its parent; null when the parent has none.</summary>
    public WorkProjectNavigationDto? ParentProject { get; set; }

    /// <summary>
    /// Where the work item's effective project comes from: WorkItem when set on the work item itself, Parent when
    /// inherited from its parent, None when it has no project.
    /// </summary>
    public required string ProjectSource { get; set; }

    public void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<WorkItem, WorkItemProjectInfoDto>()
            .Map(dest => dest.Key, src => src.Key.ToString())
            .Map(dest => dest.HasParent, src => src.ParentId.HasValue)
            .Map(dest => dest.Project, src => src.Project != null
                ? src.Project
                : null)
            .Map(dest => dest.ParentProject, src => src.ParentProject != null
                ? src.ParentProject
                : null)
            .Map(dest => dest.ProjectSource, src => src.ProjectId.HasValue
                ? WorkItemProjectSource.WorkItem
                : src.ParentProjectId.HasValue
                    ? WorkItemProjectSource.Parent
                    : WorkItemProjectSource.None);
    }
}
