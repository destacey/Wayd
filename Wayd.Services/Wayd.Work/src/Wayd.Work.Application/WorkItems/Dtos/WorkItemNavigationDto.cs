using Wayd.Common.Application.Dtos;
namespace Wayd.Work.Application.WorkItems.Dtos;

/// <summary>A compact reference to a work item: its id, key, title and workspace.</summary>
public sealed record WorkItemNavigationDto : IMapFrom<WorkItem>
{
    /// <summary>The work item's id.</summary>
    public required Guid Id { get; set; }

    /// <summary>The work item's key: its workspace key and number, such as <c>ABC-123</c>.</summary>
    public required string Key { get; set; }

    /// <summary>The work item's title.</summary>
    public required string Title { get; set; }

    /// <summary>The key of the workspace the work item belongs to.</summary>
    public required string WorkspaceKey { get; set; }
    /// <summary>The link to the work item in the outside system it came from, when its workspace has one.</summary>
    public SourceLinkDto? SourceLink { get; set; }

    public void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<WorkItem, WorkItemNavigationDto>()
            .Map(dest => dest.WorkspaceKey, src => src.Workspace.Key)
            .Map(dest => dest.SourceLink, src => src.Workspace.SourceSystem == null ? null : SourceLinkDto.Create(src.Workspace.SourceSystem.WorkItemUrlTemplate, src.Workspace.SourceSystem.SystemName, src.ExternalId));
    }
}
