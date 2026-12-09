using Wayd.Common.Application.Dtos;
using Wayd.Common.Application.Employees.Dtos;
using Wayd.Common.Domain.Enums.Planning;
using Wayd.Work.Application.WorkItems.Dtos;
using Wayd.Work.Application.Iterations.Dtos;
using Wayd.Work.Application.WorkProjects.Dtos;
using Wayd.Work.Application.Workspaces.Dtos;

namespace Wayd.Work.Application.WorkTeams.Dtos;

/// <summary>
/// A work item on a team's backlog, with the backlog health checks that flagged it.
/// </summary>
public sealed record BacklogHealthWorkItemDto : IMapFrom<WorkItem>
{
    /// <summary>The work item's id.</summary>
    public Guid Id { get; set; }

    /// <summary>The work item's key: its workspace key and number, such as <c>ABC-123</c>.</summary>
    public required string Key { get; set; }

    /// <summary>The work item's title.</summary>
    public required string Title { get; set; }

    /// <summary>The workspace the work item belongs to.</summary>
    public required WorkspaceNavigationDto Workspace { get; set; }

    /// <summary>The name of the work item's type, such as User Story or Bug.</summary>
    public required string Type { get; set; }

    /// <summary>The name of the work item's status in its workflow, such as New or In Progress.</summary>
    public required string Status { get; set; }

    /// <summary>The category the status falls in: Proposed or Active, since the backlog holds only open work.</summary>
    public required SimpleNavigationDto StatusCategory { get; set; }

    /// <summary>The work item's parent in the work item hierarchy; null when it has none.</summary>
    public WorkItemNavigationDto? Parent { get; set; }

    /// <summary>The sprint the work item is in; null when it is in no sprint.</summary>
    public WorkIterationNavigationDto? Sprint { get; set; }

    /// <summary>
    /// The employee the work item is assigned to; null when it is unassigned or the assignee is not a known employee.
    /// </summary>
    public EmployeeNavigationDto? AssignedTo { get; set; }

    /// <summary>
    /// The project the work item counts toward: its own project, or else the one it inherits from its parent; null when
    /// neither is set.
    /// </summary>
    public WorkProjectNavigationDto? Project { get; set; }

    /// <summary>
    /// The item's estimate in the team's sizing method; null when it has none, or when the team sizes by count.
    /// </summary>
    public double? Estimate { get; set; }

    /// <summary>When the work item was created in its source system.</summary>
    public Instant Created { get; set; }

    /// <summary>When the work item was last changed in its source system; the Stale check reads it.</summary>
    public Instant LastModified { get; set; }

    /// <summary>
    /// When work on the item started, as it first entered an Active status; the done time when it skipped Active; null
    /// when it has not started.
    /// </summary>
    public Instant? Activated { get; set; }
    /// <summary>The link to the work item in the outside system it came from, when its workspace has one.</summary>
    public SourceLinkDto? SourceLink { get; set; }

    /// <summary>
    /// The item's position in the team's backlog, 1 being the next to be worked.
    /// </summary>
    public int Rank { get; set; }

    /// <summary>
    /// The checks that flagged the item, as <c>BacklogHealthCheck</c> values.
    /// </summary>
    public List<SimpleNavigationDto> Flags { get; set; } = [];

    public void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<WorkItem, BacklogHealthWorkItemDto>()
            .Map(dest => dest.Key, src => src.Key.ToString())
            .Map(dest => dest.Type, src => src.Type.Name)
            .Map(dest => dest.Status, src => src.StatusName)
            .Map(dest => dest.StatusCategory, src => SimpleNavigationDto.FromEnum(src.StatusCategory))
            .Map(dest => dest.Sprint, src => src.Iteration != null && src.Iteration.Type == IterationType.Sprint ? src.Iteration : null)
            .Map(dest => dest.AssignedTo, src => src.AssignedTo == null ? null : EmployeeNavigationDto.From(src.AssignedTo))
            .Map(dest => dest.Project, src => src.Project != null
                ? src.Project
                : src.ParentProject != null
                    ? src.ParentProject
                    : null)
            .Map(dest => dest.Activated, src => src.ActivatedTimestamp)
            .Map(dest => dest.SourceLink, src => src.Workspace.SourceSystem == null ? null : SourceLinkDto.Create(src.Workspace.SourceSystem.WorkItemUrlTemplate, src.Workspace.SourceSystem.SystemName, src.ExternalId))
            .Ignore(dest => dest.Estimate)
            .Ignore(dest => dest.Rank)
            .Ignore(dest => dest.Flags);
    }
}
