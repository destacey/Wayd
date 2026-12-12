using Wayd.Common.Application.Dtos;
using Wayd.Common.Application.Employees.Dtos;
using Wayd.Common.Domain.Enums.Planning;
using Wayd.Work.Application.Iterations.Dtos;
using Wayd.Work.Application.WorkProjects.Dtos;
using Wayd.Work.Application.Workspaces.Dtos;
using Wayd.Work.Application.WorkTeams.Dtos;
using Wayd.Work.Application.WorkTypes.Dtos;

namespace Wayd.Work.Application.WorkItems.Dtos;

/// <summary>A work item with its full details; returned by the get-work-item operation.</summary>
public sealed record WorkItemDetailsDto : IMapFrom<WorkItem>
{
    /// <summary>The work item's id.</summary>
    public Guid Id { get; set; }

    /// <summary>The work item's key: its workspace key and number, such as <c>ABC-123</c>.</summary>
    public required string Key { get; set; }

    /// <summary>
    /// The work item's id in its source system, such as the Azure DevOps work item id; null for a work item that did
    /// not come from one.
    /// </summary>
    public int? ExternalId { get; set; }

    /// <summary>The work item's title.</summary>
    public required string Title { get; set; }

    /// <summary>The workspace the work item belongs to.</summary>
    public required WorkspaceNavigationDto Workspace { get; set; }

    /// <summary>The work item's type.</summary>
    public required WorkTypeNavigationDto Type { get; set; }

    /// <summary>The name of the work item's status in its workflow, such as New or In Progress.</summary>
    public required string Status { get; set; }

    /// <summary>The category the status falls in: Proposed, Active, Done or Removed.</summary>
    public required SimpleNavigationDto StatusCategory { get; set; }

    /// <summary>
    /// The work item's priority from its source system, where a lower number is more urgent; null when not set.
    /// </summary>
    public int? Priority { get; set; }

    /// <summary>The work item's parent in the work item hierarchy; null when it has none.</summary>
    public WorkItemNavigationDto? Parent { get; set; }

    /// <summary>The team the work item is assigned to; null when it has none.</summary>
    public WorkTeamNavigationDto? Team { get; set; }

    /// <summary>The sprint the work item is in; null when it is in no sprint.</summary>
    public WorkIterationNavigationDto? Sprint { get; set; }

    /// <summary>
    /// The employee the work item is assigned to; null when it is unassigned or the assignee is not a known employee.
    /// </summary>
    public EmployeeNavigationDto? AssignedTo { get; set; }

    /// <summary>When the work item was created in its source system.</summary>
    public Instant Created { get; set; }

    /// <summary>The employee who created the work item; null when unknown or not a known employee.</summary>
    public EmployeeNavigationDto? CreatedBy { get; set; }

    /// <summary>When the work item was last changed in its source system.</summary>
    public Instant LastModified { get; set; }

    /// <summary>The employee who last changed the work item; null when unknown or not a known employee.</summary>
    public EmployeeNavigationDto? LastModifiedBy { get; set; }

    /// <summary>
    /// When work on the item started, as it first entered an Active status; the done time when it skipped Active; null
    /// when it has not started.
    /// </summary>
    public Instant? ActivatedTimestamp { get; set; }

    /// <summary>
    /// When the work item was finished, as it entered a Done or Removed status; null while it is open.
    /// </summary>
    public Instant? DoneTimestamp { get; set; }

    /// <summary>
    /// The project the work item counts toward: its own project, or else the one it inherits from its parent; null when
    /// neither is set.
    /// </summary>
    public WorkProjectNavigationDto? Project { get; set; }

    /// <summary>
    /// Where <c>project</c> comes from: WorkItem when set on the work item itself, Parent when inherited from its
    /// parent, None when it has no project.
    /// </summary>
    public required string ProjectSource { get; set; }
    /// <summary>The link to the work item in the outside system it came from, when its workspace has one.</summary>
    public SourceLinkDto? SourceLink { get; set; }

    /// <summary>
    /// The story points estimate, the relative size a team sets in sprint planning; null when unestimated.
    /// </summary>
    public double? StoryPoints { get; set; }

    /// <summary>The level-of-effort estimate, often set on features and epics for longer-term planning; null when unestimated.</summary>
    public double? Effort { get; set; }

    /// <summary>The size estimate, the CMMI process's requirement estimate; null when unestimated.</summary>
    public double? Size { get; set; }

    /// <summary>The work item's tags; empty when it has none.</summary>
    public List<string> Tags { get; set; } = [];

    /// <summary>
    /// The work item's description as Markdown, synced from its source system; null when it has none. Images in
    /// the source appear as links to it.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>The work item's acceptance criteria as Markdown, synced from its source system; null when it has none.</summary>
    public string? AcceptanceCriteria { get; set; }

    /// <summary>A bug's steps to reproduce as Markdown, synced from its source system; null when it has none.</summary>
    public string? ReproSteps { get; set; }

    public void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<WorkItem, WorkItemDetailsDto>()
            .Map(dest => dest.Key, src => src.Key.ToString())
            .Map(dest => dest.Status, src => src.StatusName)
            .Map(dest => dest.StatusCategory, src => SimpleNavigationDto.FromEnum(src.StatusCategory))
            .Map(dest => dest.Team, src => src.Team)
            .Map(dest => dest.Sprint, src => src.Iteration != null && src.Iteration.Type == IterationType.Sprint ? src.Iteration : null)
            .Map(dest => dest.AssignedTo, src => src.AssignedTo == null ? null : EmployeeNavigationDto.From(src.AssignedTo))
            .Map(dest => dest.CreatedBy, src => src.CreatedBy == null ? null : EmployeeNavigationDto.From(src.CreatedBy))
            .Map(dest => dest.LastModifiedBy, src => src.LastModifiedBy == null ? null : EmployeeNavigationDto.From(src.LastModifiedBy))
            .Map(dest => dest.Project, src => src.Project != null
                ? src.Project
                : src.ParentProject != null
                    ? src.ParentProject
                    : null)
            .Map(dest => dest.ProjectSource, src => src.ProjectId.HasValue
                ? WorkItemProjectSource.WorkItem
                : src.ParentProjectId.HasValue
                    ? WorkItemProjectSource.Parent
                    : WorkItemProjectSource.None)
            .Map(dest => dest.SourceLink, src => src.Workspace.SourceSystem == null ? null : SourceLinkDto.Create(src.Workspace.SourceSystem.WorkItemUrlTemplate, src.Workspace.SourceSystem.SystemName, src.ExternalId))
            .Map(dest => dest.Tags, src => src.Tags.Select(t => t.Value).ToList())
            .Map(dest => dest.Description, src => src.ExtendedProps == null ? null : src.ExtendedProps.Description)
            .Map(dest => dest.AcceptanceCriteria, src => src.ExtendedProps == null ? null : src.ExtendedProps.AcceptanceCriteria)
            .Map(dest => dest.ReproSteps, src => src.ExtendedProps == null ? null : src.ExtendedProps.ReproSteps);
    }
}
