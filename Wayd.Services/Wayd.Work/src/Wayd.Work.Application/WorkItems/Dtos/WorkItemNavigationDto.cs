using Wayd.Common.Application.Dtos;
namespace Wayd.Work.Application.WorkItems.Dtos;

public sealed record WorkItemNavigationDto : IMapFrom<WorkItem>
{
    public required Guid Id { get; set; }
    public required string Key { get; set; }
    public required string Title { get; set; }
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
