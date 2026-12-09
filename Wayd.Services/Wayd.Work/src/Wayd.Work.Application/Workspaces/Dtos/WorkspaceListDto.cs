using Wayd.Common.Application.Dtos;

namespace Wayd.Work.Application.Workspaces.Dtos;

/// <summary>A workspace in the workspace list.</summary>
public sealed record WorkspaceListDto : IMapFrom<Workspace>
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

    /// <summary>Whether the workspace is active.</summary>
    public bool IsActive { get; set; }

    public void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<Workspace, WorkspaceListDto>()
            .Map(dest => dest.Key, src => src.Key.ToString())
            .Map(dest => dest.Ownership, src => SimpleNavigationDto.FromEnum(src.OwnershipInfo.Ownership));
    }
}
