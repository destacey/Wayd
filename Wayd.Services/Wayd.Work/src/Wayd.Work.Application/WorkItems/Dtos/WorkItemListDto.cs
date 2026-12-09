using Wayd.Common.Application.Dtos;
using Wayd.Common.Application.Employees.Dtos;
using Wayd.Common.Domain.Enums.Planning;
using Wayd.Work.Application.Iterations.Dtos;
using Wayd.Work.Application.WorkProjects.Dtos;
using Wayd.Work.Application.Workspaces.Dtos;
using Wayd.Work.Application.WorkTeams.Dtos;
using Wayd.Work.Application.WorkTypes.Dtos;
// The DTO's own StatusCategory property hides the enum's name.
using StatusCategories = Wayd.Common.Domain.StatusWorkflows.Enums.StatusCategory;

namespace Wayd.Work.Application.WorkItems.Dtos;

/// <summary>A work item in a work item list.</summary>
public sealed record WorkItemListDto : IMapFrom<WorkItem>
{
    // Named constant for the Done status category id to avoid repeated casts
    private const int DoneStatusCategoryId = (int)StatusCategories.Done;

    /// <summary>The work item's id.</summary>
    public Guid Id { get; set; }

    /// <summary>The work item's key: its workspace key and number, such as <c>ABC-123</c>.</summary>
    public required string Key { get; set; }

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

    /// <summary>The item's stack rank from its source system, which orders its backlog; lower comes first.</summary>
    public double StackRank { get; set; }

    /// <summary>
    /// The story points estimate, the relative size a team sets in sprint planning; null when unestimated.
    /// </summary>
    public double? StoryPoints { get; set; }

    /// <summary>The level-of-effort estimate, Scrum's backlog item estimate; null when unestimated.</summary>
    public double? Effort { get; set; }

    /// <summary>The size estimate, the CMMI process's requirement estimate; null when unestimated.</summary>
    public double? Size { get; set; }

    /// <summary>
    /// The project the work item counts toward: its own project, or else the one it inherits from its parent; null when
    /// neither is set.
    /// </summary>
    public WorkProjectNavigationDto? Project { get; set; }
    /// <summary>The link to the work item in the outside system it came from, when its workspace has one.</summary>
    public SourceLinkDto? SourceLink { get; set; }

    /// <summary>When the work item was created in its source system.</summary>
    public Instant Created { get; set; }

    /// <summary>
    /// When work on the item started, as it first entered an Active status; the done time when it skipped Active; null
    /// when it has not started.
    /// </summary>
    public Instant? Activated { get; set; }

    /// <summary>
    /// When the work item was finished, as it entered a Done or Removed status; null while it is open.
    /// </summary>
    public Instant? Done { get; set; }

    /// <summary>The work item's tags; empty when it has none.</summary>
    public List<string> Tags { get; set; } = [];

    /// <summary>
    /// Days from <c>activated</c> to <c>done</c>, for a work item in the Done category; null otherwise.
    /// </summary>
    public double? CycleTime => Activated.HasValue && Done.HasValue && !Activated.Value.Equals(Done.Value) && StatusCategory?.Id == DoneStatusCategoryId
        ? (Done.Value - Activated.Value).ToTimeSpan().TotalDays
        : null;

    public void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<WorkItem, WorkItemListDto>()
            .Map(dest => dest.Key, src => src.Key.ToString())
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
            .Map(dest => dest.Activated, src => src.ActivatedTimestamp)
            .Map(dest => dest.Done, src => src.DoneTimestamp)
            .Map(dest => dest.Tags, src => src.Tags.Select(t => t.Value).ToList());
    }
}

public static class WorkItemListDtoExtensions
{
    public static IEnumerable<WorkItemListDto> OrderByKey(this IEnumerable<WorkItemListDto> query, bool ascending)
    {
        return ascending
            ? query.OrderBy(x => x.Key[..x.Key.IndexOf('-')])
                   .ThenBy(x => int.Parse(x.Key[(x.Key.IndexOf('-') + 1)..]))
            : query.OrderByDescending(x => x.Key[..x.Key.IndexOf('-')])
                   .ThenByDescending(x => int.Parse(x.Key[(x.Key.IndexOf('-') + 1)..]));
    }
}
