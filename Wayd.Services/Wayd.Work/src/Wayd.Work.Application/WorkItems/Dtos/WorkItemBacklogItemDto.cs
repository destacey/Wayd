using Wayd.Common.Application.Dtos;
using Wayd.Common.Application.Employees.Dtos;
using Wayd.Common.Domain.Enums.Planning;
using Wayd.Work.Application.Iterations.Dtos;
using Wayd.Work.Application.WorkProjects.Dtos;
using Wayd.Work.Application.Workspaces.Dtos;
using Wayd.Work.Application.WorkTeams.Dtos;

namespace Wayd.Work.Application.WorkItems.Dtos;

/// <summary>
/// An open requirement-level work item in a team's backlog, ranked within it; returned by the team backlog operation.
/// </summary>
public sealed record WorkItemBacklogItemDto : IMapFrom<WorkItem>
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

    /// <summary>The category the status falls in: Proposed, Active, Done or Removed.</summary>
    public required SimpleNavigationDto StatusCategory { get; set; }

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

    /// <summary>The work item's 1-based position in the backlog, ordered by <c>stackRank</c>, then creation.</summary>
    public int Rank { get; set; }

    /// <summary>Not filled by any current operation; always null.</summary>
    public int? ParentRank { get; set; }

    /// <summary>
    /// The project the work item counts toward: its own project, or else the one it inherits from its parent; null when
    /// neither is set.
    /// </summary>
    public WorkProjectNavigationDto? Project { get; set; }
    /// <summary>The link to the work item in the outside system it came from, when its workspace has one.</summary>
    public SourceLinkDto? SourceLink { get; set; }

    /// <summary>The item's stack rank from its source system, which orders its backlog.</summary>
    public double StackRank { get; set; }

    /// <summary>
    /// The story points estimate, the relative size a team sets in sprint planning; null when unestimated.
    /// </summary>
    public double? StoryPoints { get; set; }

    /// <summary>The level-of-effort estimate, Scrum's backlog item estimate; null when unestimated.</summary>
    public double? Effort { get; set; }

    /// <summary>The size estimate, the CMMI process's requirement estimate; null when unestimated.</summary>
    public double? Size { get; set; }

    /// <summary>The work item's tags; empty when it has none.</summary>
    public List<string> Tags { get; set; } = [];

    public void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<WorkItem, WorkItemBacklogItemDto>()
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
            .Map(dest => dest.SourceLink, src => src.Workspace.SourceSystem == null ? null : SourceLinkDto.Create(src.Workspace.SourceSystem.WorkItemUrlTemplate, src.Workspace.SourceSystem.SystemName, src.ExternalId))
            .Map(dest => dest.Tags, src => src.Tags.Select(t => t.Value).ToList());
    }
}
