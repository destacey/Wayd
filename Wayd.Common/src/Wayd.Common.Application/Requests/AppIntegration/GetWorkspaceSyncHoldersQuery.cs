namespace Wayd.Common.Application.Requests.AppIntegration;

/// <summary>
/// The connections that still sync a Wayd workspace: every connection, not deleted, that has the workspace set up for
/// one of its projects, whether or not its sync is paused. Empty once the connection that held it was deleted, or
/// once the project left the outside system. Read before a workspace is released, which no holder may outlive.
/// </summary>
/// <param name="WorkspaceId">The Wayd workspace.</param>
public sealed record GetWorkspaceSyncHoldersQuery(Guid WorkspaceId) : IQuery<IReadOnlyList<WorkspaceSyncHolderDto>>;

/// <summary>A connection that syncs a workspace.</summary>
/// <param name="Id">The connection's id.</param>
/// <param name="Name">The connection's name, for the message that names it.</param>
public sealed record WorkspaceSyncHolderDto(Guid Id, string Name);
