using Ardalis.GuardClauses;
using CSharpFunctionalExtensions;
using Wayd.Common.Domain;
using Wayd.Common.Domain.Enums.AppIntegrations;
using Wayd.Common.Domain.Events.WorkManagement.Workspaces;
using Wayd.Common.Extensions;
using Wayd.Common.Models;
using Wayd.Work.Domain.Interfaces;
using NodaTime;

namespace Wayd.Work.Domain.Models;

/// <summary>
/// Represents a workspace that organizes and manages work items, processes, and related metadata.
/// </summary>
/// <remarks>A workspace is a central entity that contains work items and is associated with a specific work
/// process. It supports operations such as adding and removing work items, updating workspace properties, and managing
/// activation and deactivation states. Workspaces can be either owned internally or managed externally, with optional
/// support for external work item URL templates.</remarks>
public sealed class Workspace : BaseSoftDeletableEntity, IActivatable<WorkspaceActivatableArgs, Instant>, IHasWorkspaceIdAndKey, IHasOwnershipInfo
{
    private readonly List<WorkItem> _workItems = [];

    private Workspace() { }

    private Workspace(WorkspaceKey key, string name, string? description, OwnershipInfo ownershipInfo, Guid workProcessId)
    {
        Key = key;
        Name = name;
        Description = description;
        OwnershipInfo = Guard.Against.Null(ownershipInfo);
        WorkProcessId = workProcessId;
    }

    /// <summary>A unique key to identify the workspace.</summary>
    public WorkspaceKey Key
    {
        get;
        private set => field = Guard.Against.Null(value, nameof(Key));
    } = null!;

    /// <summary>
    /// The name of the workspace.
    /// </summary>
    public string Name
    {
        get;
        private set => field = Guard.Against.NullOrWhiteSpace(value, nameof(Name)).Trim();
    } = null!;

    /// <summary>
    /// The description of the workspace.
    /// </summary>
    public string? Description
    {
        get;
        private set => field = value.NullIfWhiteSpacePlusTrim();
    }

    /// <summary>
    /// The ownership information for this workspace.
    /// </summary>
    public OwnershipInfo OwnershipInfo { get; private set; } = default!;

    /// <summary>
    /// The foreign key for the work process.
    /// </summary>
    public Guid WorkProcessId { get; private set; }

    /// <summary>
    /// The work process assigned to the workspace.
    /// </summary>
    public WorkProcess? WorkProcess { get; private set; }

    /// <summary>
    /// The outside system the workspace corresponds to, joined when read; null when it has no external reference or
    /// Work holds no copy of its system. Links back to the system are built from it.
    /// </summary>
    public WorkspaceSourceSystem? SourceSystem { get; private set; }

    /// <summary>
    /// Indicates whether the workspace is active or not.  Inactive workspaces will be locked.  This means that
    /// users won't be able to add or updated work items.
    /// </summary>
    public bool IsActive { get; private set; } = true;

    /// <summary>
    /// The source's opaque token for where the work item history sync left off; null before the
    /// first history sync, or after a full sync cleared the history to replay it.
    /// </summary>
    public string? WorkItemHistoryWatermark { get; private set; }

    /// <summary>
    /// When a work item history sync first read the workspace's history through to the source's last
    /// batch; null until then. The source returns history from the beginning, so once this is set the
    /// stored history is complete, and before it a read that stopped part way is missing its most
    /// recent revisions. Kept through later full syncs, which replay onto history already stored.
    /// </summary>
    public Instant? WorkItemHistoryBackfilledOn { get; private set; }

    /// <summary>
    /// Whether the workspace's next sync must be a full one, whatever kind was asked for: every work item read
    /// again and its history rebuilt from the stored revisions. Set when stored statuses must be resolved anew,
    /// and cleared by the sync that does it.
    /// </summary>
    public bool NeedsFullSync { get; private set; }

    /// <summary>
    /// The newest change the source reported among the work items read by the last item sync whose every step
    /// succeeded; null before one has. A differential sync reads what changed after it. Kept apart from the items'
    /// own change times because a sync that fails part way has saved some of the items it read, and the newest of
    /// those can be later than one it never reached.
    /// </summary>
    public Instant? WorkItemsSyncedThrough { get; private set; }

    /// <summary>
    /// A collection of work items in the workspace.
    /// </summary>
    public IReadOnlyCollection<WorkItem> WorkItems => _workItems.AsReadOnly();

    /// <summary>
    /// Creates a work item within the workspace.
    /// </summary>
    /// <param name="workItem"></param>
    /// <returns></returns>
    public Result AddWorkItem(WorkItem workItem)
    {
        if (!IsActive)
            return Result.Failure("Unable to create work items within an inactive work space.");

        // TODO: validate unique key, currently handled by the database

        _workItems.Add(workItem);
        return Result.Success();
    }

    /// <summary>
    /// Removes work items from the workspace.
    /// </summary>
    /// <param name="workItemIds"></param>
    /// <returns></returns>
    public Result RemoveWorkItems(IEnumerable<Guid> workItemIds)
    {
        if (!IsActive)
            return Result.Failure("Unable to remove work items in an inactive work space.");

        foreach (var workItemId in workItemIds)
        {
            var workItem = _workItems.FirstOrDefault(x => x.Id == workItemId);
            if (workItem != null)
                _workItems.Remove(workItem);
        }

        return Result.Success();
    }

    /// <summary>
    /// The process for updating the workspace properties.
    /// </summary>
    /// <param name="name"></param>
    /// <param name="description"></param>
    /// <param name="timestamp"></param>
    /// <returns></returns>
    public Result Update(string name, string? description, Instant timestamp)
    {
        var newName = name.Trim();
        var newDescription = description?.Trim();

        // return success if no changes
        if (string.Equals(Name, newName, StringComparison.Ordinal)
            && string.Equals(Description, newDescription, StringComparison.Ordinal))
            return Result.Success();

        Name = newName;
        Description = newDescription;

        return Result.Success();
    }

    /// <summary>
    /// Records where the work item history sync left off. Saved with the history it covers, so the
    /// next sync resumes after the last batch that was stored.
    /// </summary>
    public void SetWorkItemHistoryWatermark(string? watermark)
    {
        WorkItemHistoryWatermark = watermark;
    }

    /// <summary>
    /// Records that a history sync reached the source's last batch. Only the first time counts:
    /// history is complete from then on.
    /// </summary>
    public void WorkItemHistoryReadToEnd(Instant now)
    {
        WorkItemHistoryBackfilledOn ??= now;
    }

    /// <summary>
    /// Records that an item sync completed every step, having read items changed up to <paramref name="through"/>.
    /// Only moves forward: a sync that read nothing newer, such as a full sync after the newest item was deleted,
    /// leaves the point already reached.
    /// </summary>
    /// <returns>Whether the point moved.</returns>
    public bool WorkItemsSynced(Instant through)
    {
        if (WorkItemsSyncedThrough >= through)
            return false;

        WorkItemsSyncedThrough = through;
        return true;
    }

    /// <summary>Records that a full sync read the workspace's items and rebuilt its history.</summary>
    public void FullSyncCompleted()
    {
        NeedsFullSync = false;
    }

    public Result SetSystemId(string systemId)
    {
        // TODO: this method is temporary until all external workspaces have their system ids set

        if (OwnershipInfo.Ownership is not Ownership.Managed)
            return Result.Failure($"Unable to set the SystemId for an {OwnershipInfo.Ownership.GetDisplayName()} workspace.");

        var systemIdTrimmed = systemId?.Trim();

        if (OwnershipInfo.SystemId is not null)
        {
            return OwnershipInfo.SystemId == systemIdTrimmed
                ? Result.Success()
                : Result.Failure("SystemId has already been set and cannot be changed to a different value.");
        }

        OwnershipInfo = OwnershipInfo.CreateExternalOwned((Connector)OwnershipInfo.Connector!, systemIdTrimmed, OwnershipInfo.ExternalId!);

        return Result.Success();
    }

    /// <summary>
    /// Changes the work process assigned to this externally-managed workspace.
    /// This is used when the external system (e.g., Azure DevOps) reassigns
    /// a project to a different process.
    /// </summary>
    /// <param name="newWorkProcessId">The internal ID of the new work process.</param>
    /// <param name="timestamp">The timestamp of the change.</param>
    /// <returns>A result indicating success or failure.</returns>
    public Result ChangeWorkProcess(Guid newWorkProcessId, Instant timestamp)
    {
        Guard.Against.Default(newWorkProcessId, nameof(newWorkProcessId));

        if (OwnershipInfo.Ownership is not Ownership.Managed)
            return Result.Failure("Unable to change the work process on a non-managed workspace.");

        if (WorkProcessId == newWorkProcessId)
            return Result.Success();

        WorkProcessId = newWorkProcessId;

        return Result.Success();
    }

    /// <summary>
    /// Hands the managed workspace to Wayd's users, after which no sync writes it or its work items. The external
    /// reference is kept, so a connection to the same project can adopt the workspace again instead of creating a
    /// second one. The caller makes sure no connection still holds it.
    /// </summary>
    /// <param name="actor">Who released the workspace, for the event.</param>
    /// <param name="timestamp">The timestamp of the change.</param>
    /// <returns>Success, or a failure when the workspace is not managed.</returns>
    public Result Release(EventActor actor, Instant timestamp)
    {
        var released = OwnershipInfo.Release();
        if (released.IsFailure)
            return Result.Failure(released.Error);

        OwnershipInfo = released.Value;

        AddDomainEvent(new WorkspaceReleasedEvent(Id, Key.Value, OwnershipInfo.Connector!.Value, OwnershipInfo.SystemId, OwnershipInfo.ExternalId!, actor, timestamp));

        return Result.Success();
    }

    /// <summary>
    /// Hands a workspace Wayd owns to the sync of the given outside record, keeping its id, key and work items. A
    /// workspace released from a sync can only be adopted as the record it was released from.
    /// </summary>
    /// <param name="reference">The outside record the workspace corresponds to.</param>
    /// <param name="actor">Who adopted the workspace, for the event.</param>
    /// <param name="timestamp">The timestamp of the change.</param>
    /// <returns>Success, or the reason the workspace cannot be adopted.</returns>
    public Result Adopt(ExternalReference reference, EventActor actor, Instant timestamp)
    {
        var previous = OwnershipInfo;
        var adopted = previous.Adopt(reference);
        if (adopted.IsFailure)
            return Result.Failure(adopted.Error);

        OwnershipInfo = adopted.Value;

        AddDomainEvent(new WorkspaceAdoptedEvent(
            Id,
            Key.Value,
            previous.Connector,
            previous.SystemId,
            previous.ExternalId,
            OwnershipInfo.Connector!.Value,
            OwnershipInfo.SystemId,
            OwnershipInfo.ExternalId!,
            actor,
            timestamp));

        return Result.Success();
    }

    /// <summary>The process for activating a workspace.</summary>
    /// <param name="args">The arguments.</param>
    /// <returns>Result that indicates success or a list of errors</returns>
    public Result Activate(WorkspaceActivatableArgs args)
    {
        if (WorkProcessId != args.WorkProcess.Id)
            return Result.Failure($"Unable to activate the workspace because the work process does not match the workspace work process.");

        if (!args.WorkProcess.IsActive)
            return Result.Failure($"Unable to activate the workspace because the work process is not active.");

        if (!IsActive)
        {
            IsActive = true;
        }

        return Result.Success();
    }

    /// <summary>The process for deactivating a workspace.</summary>
    /// <param name="args">The arguments.</param>
    /// <returns>Result that indicates success or a list of errors</returns>
    public Result Deactivate(Instant timestamp)
    {
        if (IsActive)
        {
            // TODO is there logic that would prevent deactivation?
            IsActive = false;
        }

        return Result.Success();
    }

    /// <summary>Creates an owned Workspace.</summary>
    /// <param name="key">The key.</param>
    /// <param name="name">The name.</param>
    /// <param name="description">The description.</param>
    /// <param name="workProcessId">The work process.</param>
    /// <param name="timestamp">The timestamp.</param>
    /// <returns></returns>
    public static Workspace Create(WorkspaceKey key, string name, string? description, Guid workProcessId, Instant timestamp)
    {
        var workspace = new Workspace(key, name, description, OwnershipInfo.CreateWaydOwned(), workProcessId);

        return workspace;
    }

    /// <summary>Creates a managed Workspace linked to a external id.</summary>
    /// <param name="key">The key.</param>
    /// <param name="name">The name.</param>
    /// <param name="description">The description.</param>
    /// <param name="externalId">The external identifier.</param>
    /// <param name="workProcess">The work process.</param>
    /// <param name="timestamp">The timestamp.</param>
    /// <returns></returns>
    public static Workspace CreateExternal(WorkspaceKey key, string name, string? description, OwnershipInfo ownershipInfo, Guid workProcessId, Instant timestamp)
    {
        var workspace = new Workspace(key, name, description, ownershipInfo, workProcessId);

        return workspace;
    }
}
