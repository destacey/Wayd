using Wayd.Common.Domain.Enums;

namespace Wayd.AppIntegration.Application.Connections.Dtos.AzureDevOps;

/// <summary>
/// A project the connection lists but has not set up, which already has a Wayd workspace from an earlier connection
/// to the same organization. A managed one is taken over rather than set up again.
/// </summary>
public sealed record AzureDevOpsExistingWorkspaceDto
{
    /// <summary>The project's id in Azure DevOps.</summary>
    public Guid WorkspaceExternalId { get; init; }

    /// <summary>The Wayd workspace's id.</summary>
    public Guid WorkspaceId { get; init; }

    /// <summary>The Wayd workspace's key, which a take over keeps.</summary>
    public required string WorkspaceKey { get; init; }

    /// <summary>The Wayd workspace's name.</summary>
    public required string WorkspaceName { get; init; }

    /// <summary>
    /// Managed while a sync writes the workspace, and only then can it be taken over; Owned once an admin has
    /// released it to Wayd.
    /// </summary>
    public Ownership Ownership { get; init; }

    /// <summary>The connection that holds the workspace now, or null when none does.</summary>
    public AzureDevOpsWorkspaceHolderDto? HeldBy { get; init; }
}

/// <summary>A connection that holds a Wayd workspace.</summary>
/// <param name="IsDeleted">Whether the connection was deleted; it no longer syncs the workspace.</param>
public sealed record AzureDevOpsWorkspaceHolderDto(Guid Id, string Name, bool IsDeleted);
