using Wayd.Common.Application.Interfaces.ExternalWork;

namespace Wayd.Integrations.Abstractions;

/// <summary>
/// Connector-neutral contract for pulling work items from an external system. One implementation
/// per connector, registered as a keyed transient by <see cref="Connector"/> value. The runner
/// (<c>IWorkSyncRunner</c>) consumes this interface and is unaware of any connector-specific concepts
/// such as Azure DevOps work processes or Jira projects.
/// </summary>
public interface IWorkItemSource
{
    /// <summary>The connector this source serves.</summary>
    Connector Connector { get; }

    /// <summary>
    /// Bind this source instance to a specific connection. Called once by the factory before any
    /// sync method is invoked. Sources should cast the descriptor's boxed configuration here and
    /// fail fast if the shape is wrong.
    /// </summary>
    Result Bind(SyncableConnectionDescriptor descriptor);

    /// <summary>Cheap reachability/auth check.</summary>
    Task<Result> TestConnection(CancellationToken cancellationToken);

    /// <summary>Returns the external system identifier (e.g. AzDO instance id).</summary>
    Task<Result<string>> GetSystemId(CancellationToken cancellationToken);

    /// <summary>
    /// Refresh the connection's inventory of processes / workspaces / teams from the external
    /// system. Called once per connection at the start of every sync run.
    /// </summary>
    Task<Result> RefreshOrganizationConfiguration(Guid syncId, CancellationToken cancellationToken);

    /// <summary>
    /// Returns the flat list of workspaces to sync for this connection. For connectors with
    /// intermediate hierarchy the source walks it internally; the runner only sees workspaces.
    /// </summary>
    Task<Result<IReadOnlyList<WorkspaceSyncTarget>>> GetSyncPlan(CancellationToken cancellationToken);

    /// <summary>
    /// Prepare a workspace for item sync — refresh whatever schema/metadata the connector requires
    /// before <see cref="SyncIterations"/> and <see cref="SyncWorkItems"/> will produce correct
    /// results. For AzDO this is work-process (types/statuses/workflow) + workspace metadata.
    /// Failure is blocking for the workspace (the runner skips iterations/items).
    /// </summary>
    Task<Result> PrepareWorkspaceForItemSync(WorkspaceSyncTarget target, Guid syncId, CancellationToken cancellationToken);

    /// <summary>Sync iteration / sprint structure for a workspace.</summary>
    Task<Result> SyncIterations(WorkspaceSyncTarget target, string systemId, Guid syncId, CancellationToken cancellationToken);

    /// <summary>
    /// Sync work items and their relationship changes for a workspace. The source decides the
    /// "since" cutoff internally based on <paramref name="syncType"/> and returns aggregate counters.
    /// </summary>
    Task<Result<WorkspaceItemsSyncResult>> SyncWorkItems(
        WorkspaceSyncTarget target,
        SyncType syncType,
        Guid syncId,
        CancellationToken cancellationToken);

    /// <summary>
    /// Removes the connection's work items that have moved to a part of the external system the
    /// connection does not sync, such as an Azure DevOps project that is not set up, and those the
    /// external system no longer returns, such as a destroyed item. Called once per run, after
    /// <see cref="GetSyncPlan"/> and every workspace's <see cref="SyncWorkItems"/>.
    /// </summary>
    /// <param name="changedSince">
    /// Checks only items changed since then, which a move always is. Null checks every item Wayd
    /// holds: a full sync, or a connection whose earlier runs never completed this check. Only that
    /// finds an item the external system no longer returns, which never changes again.
    /// </param>
    /// <returns>How many work items were removed.</returns>
    Task<Result<int>> RemoveWorkItemsMovedOut(Instant? changedSince, Guid syncId, CancellationToken cancellationToken);

    /// <summary>
    /// Returns the next batch of work item revisions for a workspace, after
    /// <paramref name="watermark"/>; a null watermark starts from the workspace's first revision.
    /// The runner calls it again with the returned watermark until a batch reports it is the last.
    /// </summary>
    /// <remarks>
    /// Every batch that is not the last must return a watermark different from the one it was
    /// given; the runner fails the history sync when one does not, rather than ask forever. A
    /// revision may be returned again on a later call: it is skipped as already applied.
    /// </remarks>
    Task<Result<WorkItemHistoryBatch>> GetWorkItemHistory(
        WorkspaceSyncTarget target,
        string? watermark,
        CancellationToken cancellationToken);

    /// <summary>
    /// Whether <see cref="GetConnectionWorkItemHistory"/> is supported: the source can read the work item
    /// history of every workspace of the connection in one stream. Without it, the runner reads each
    /// workspace's history through <see cref="GetWorkItemHistory"/>.
    /// </summary>
    bool ReadsConnectionHistory => false;

    /// <summary>
    /// Every workspace the connection sets up, paused ones included, known once the sync plan is built. The
    /// connection's history stream stores revisions only in these: never in another connection's workspace.
    /// </summary>
    IReadOnlyCollection<Guid> ConnectionWorkspaceIds => [];

    /// <summary>
    /// Returns the next batch of work item revisions made anywhere in the external system the connection
    /// reads, each with the workspace of the connection it was made in, among <paramref name="targets"/> or
    /// the connection's paused workspaces. The runner calls
    /// it again with the returned watermark until a batch reports it is the last.
    /// </summary>
    /// <remarks>
    /// Includes revisions of items Wayd does not hold and of parts of the system no workspace syncs;
    /// the runner keeps those of items Wayd holds. The watermark rules of
    /// <see cref="GetWorkItemHistory"/> apply.
    /// </remarks>
    Task<Result<ConnectionHistoryBatch>> GetConnectionWorkItemHistory(
        IReadOnlyList<WorkspaceSyncTarget> targets,
        ConnectionHistoryPosition position,
        CancellationToken cancellationToken) =>
        Task.FromResult(Result.Failure<ConnectionHistoryBatch>($"The {Connector} connector cannot read a connection's work item history in one stream."));

    /// <summary>
    /// Returns every revision of the given work items, wherever each was made: in another project
    /// or workspace, or while the item was of a work type the workspace's history skips. The runner
    /// calls it for items whose stored revisions have gaps that
    /// <see cref="GetWorkItemHistory"/> cannot fill.
    /// </summary>
    /// <remarks>
    /// An item the source no longer holds is left out rather than failing the call. A connector that
    /// cannot read an item's revisions returns none.
    /// </remarks>
    Task<Result<IReadOnlyList<IExternalWorkItemRevision>>> GetAllRevisions(
        WorkspaceSyncTarget target,
        IReadOnlyCollection<int> workItemIds,
        CancellationToken cancellationToken);
}
