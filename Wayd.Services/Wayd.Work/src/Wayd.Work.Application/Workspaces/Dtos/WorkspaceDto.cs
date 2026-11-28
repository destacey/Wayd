using Wayd.Common.Application.Dtos;

namespace Wayd.Work.Application.Workspaces.Dtos;

public sealed record WorkspaceDto : IMapFrom<Workspace>
{
    public Guid Id { get; set; }
    public required string Key { get; set; }
    public required string Name { get; set; }
    public string? Description { get; set; }
    public required SimpleNavigationDto Ownership { get; set; }
    public required SimpleNavigationDto WorkProcess { get; set; }
    public Guid? ExternalId { get; set; }
    /// <summary>The link to the workspace in the outside system it came from, when it has one.</summary>
    public SourceLinkDto? SourceLink { get; set; }
    public bool IsActive { get; set; }

    public void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<Workspace, WorkspaceDto>()
            .Map(dest => dest.Key, src => src.Key.Value)
            .Map(dest => dest.Ownership, src => SimpleNavigationDto.FromEnum(src.OwnershipInfo.Ownership))
            .Map(dest => dest.WorkProcess, src => new SimpleNavigationDto() { Id = src.WorkProcess!.Key, Name = src.WorkProcess.Name })
            .Map(dest => dest.SourceLink, src => src.SourceSystem == null ? null : SourceLinkDto.Create(src.SourceSystem.WorkspaceUrlTemplate, src.SourceSystem.SystemName, src.OwnershipInfo.ExternalId, null));
    }
}
