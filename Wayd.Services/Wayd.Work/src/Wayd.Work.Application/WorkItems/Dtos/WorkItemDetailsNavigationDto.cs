using Wayd.Common.Application.Dtos;
using Wayd.Common.Domain.Enums.Planning;
using Wayd.Work.Application.Iterations.Dtos;
using Wayd.Work.Application.WorkTeams.Dtos;

namespace Wayd.Work.Application.WorkItems.Dtos;

/// <summary>
/// A reference to a work item with its type, status, team, sprint and timestamps, such as an end of a dependency.
/// </summary>
public sealed record WorkItemDetailsNavigationDto : IMapFrom<WorkItem>
{
    /// <summary>The work item's id.</summary>
    public required Guid Id { get; set; }

    /// <summary>The work item's key: its workspace key and number, such as <c>ABC-123</c>.</summary>
    public required string Key { get; set; }

    /// <summary>The work item's title.</summary>
    public required string Title { get; set; }

    /// <summary>The key of the workspace the work item belongs to.</summary>
    public required string WorkspaceKey { get; set; }

    /// <summary>The name of the work item's type, such as User Story or Bug.</summary>
    public required string Type { get; set; }

    /// <summary>The name of the work item's status in its workflow, such as New or In Progress.</summary>
    public required string Status { get; set; }

    /// <summary>The category the status falls in: Proposed, Active, Done or Removed.</summary>
    public required SimpleNavigationDto StatusCategory { get; set; }

    /// <summary>The team the work item is assigned to; null when it has none.</summary>
    public WorkTeamNavigationDto? Team { get; set; }

    /// <summary>The sprint the work item is in; null when it is in no sprint.</summary>
    public WorkIterationNavigationDto? Sprint { get; set; }

    /// <summary>
    /// When work on the item started, as it first entered an Active status; the done time when it skipped Active; null
    /// when it has not started.
    /// </summary>
    public Instant? ActivatedTimestamp { get; set; }

    /// <summary>
    /// When the work item was finished, as it entered a Done or Removed status; null while it is open.
    /// </summary>
    public Instant? DoneTimestamp { get; set; }
    /// <summary>The link to the work item in the outside system it came from, when its workspace has one.</summary>
    public SourceLinkDto? SourceLink { get; set; }

    public void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<WorkItem, WorkItemDetailsNavigationDto>()
            .Map(dest => dest.WorkspaceKey, src => src.Workspace.Key)
            .Map(dest => dest.Type, src => src.Type.Name)
            .Map(dest => dest.Status, src => src.StatusName)
            .Map(dest => dest.StatusCategory, src => SimpleNavigationDto.FromEnum(src.StatusCategory))
            .Map(dest => dest.Sprint, src => src.Iteration != null && src.Iteration.Type == IterationType.Sprint ? src.Iteration : null)
            .Map(dest => dest.SourceLink, src => src.Workspace.SourceSystem == null ? null : SourceLinkDto.Create(src.Workspace.SourceSystem.WorkItemUrlTemplate, src.Workspace.SourceSystem.SystemName, src.ExternalId));
    }
}
