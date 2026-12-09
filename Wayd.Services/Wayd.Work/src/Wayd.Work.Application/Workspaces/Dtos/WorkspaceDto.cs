using Wayd.Common.Application.Dtos;

namespace Wayd.Work.Application.Workspaces.Dtos;

/// <summary>
/// A workspace: a container of work items that follows one work process; returned by the get-workspace operation.
/// </summary>
public sealed record WorkspaceDto : IMapFrom<Workspace>
{
    /// <summary>The workspace's id.</summary>
    public Guid Id { get; set; }

    /// <summary>The workspace's key, the short uppercase code that prefixes its work item keys.</summary>
    public required string Key { get; set; }

    /// <summary>The workspace's name.</summary>
    public required string Name { get; set; }

    /// <summary>The workspace's description; null when it has none.</summary>
    public string? Description { get; set; }

    /// <summary>
    /// Who can change the workspace: Owned (Wayd users), Managed (written by a sync from an external system; users
    /// cannot change it) or System (built into Wayd).
    /// </summary>
    public required SimpleNavigationDto Ownership { get; set; }

    /// <summary>The work process the workspace follows; its <c>id</c> is the work process's numeric key.</summary>
    public required SimpleNavigationDto WorkProcess { get; set; }

    /// <summary>
    /// The workspace's id in the external system that syncs it, such as the Azure DevOps project id; null for a
    /// workspace that is not synced.
    /// </summary>
    public Guid? ExternalId { get; set; }
    /// <summary>The link to the workspace in the outside system it came from, when it has one.</summary>
    public SourceLinkDto? SourceLink { get; set; }

    /// <summary>Whether the workspace is active.</summary>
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
