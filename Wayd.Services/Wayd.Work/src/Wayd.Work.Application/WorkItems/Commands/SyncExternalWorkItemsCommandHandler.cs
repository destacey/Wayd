using Wayd.Common.Application.Interfaces.ExternalWork;
using Wayd.Common.Application.Requests.WorkManagement.Commands;
using Wayd.Common.Domain.AppIntegrations;
using Wayd.Common.Domain.Employees;
using Wayd.Common.Domain.Enums;
using Wayd.Common.Domain.Enums.Work;
using Wayd.Common.Application.StatusWorkflows;
using Wayd.Work.Application.Persistence;
using Wayd.Work.Application.WorkItems.Dtos;
using Wayd.Work.Application.WorkProcesses;
using Wayd.Work.Domain.Interfaces;
using Wayd.Work.Domain.Models;

namespace Wayd.Work.Application.WorkItems.Commands;

// TODO: add validation

public sealed class SyncExternalWorkItemsCommandHandler(IWorkDbContext workDbContext, IStatusWorkflowDbContext statusWorkflowDbContext, IStatusResolver statusResolver, IDateTimeProvider dateTimeProvider, ILogger<SyncExternalWorkItemsCommandHandler> logger) : ICommandHandler<SyncExternalWorkItemsCommand, ExternalWorkItemsSynced>
{
    private readonly IWorkDbContext _workDbContext = workDbContext;
    private readonly IStatusWorkflowDbContext _statusWorkflowDbContext = statusWorkflowDbContext;
    private readonly IStatusResolver _statusResolver = statusResolver;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;
    private readonly ILogger<SyncExternalWorkItemsCommandHandler> _logger = logger;

    public async Task<Result<ExternalWorkItemsSynced>> Handle(SyncExternalWorkItemsCommand request, CancellationToken cancellationToken)
    {
        if (request.WorkItems.Count == 0)
        {
            return new ExternalWorkItemsSynced(null);
        }

        // Read-only: work items are attached by foreign key, not through workspace.WorkItems (see
        // WorkItem.CreateExternal). Tracked, EF flags the OwnershipInfo complex property as modified and
        // writes the workspace on every per-chunk SaveChanges below.
        var workspace = await _workDbContext.Workspaces
            .AsNoTracking()
            .FirstOrDefaultAsync(w => w.Id == request.WorkspaceId && w.OwnershipInfo.Ownership == Ownership.Managed, cancellationToken);
        if (workspace is null)
        {
            _logger.LogWarning("Unable to sync external work items for workspace {WorkspaceId} because the workspace does not exist.", request.WorkspaceId);
            return Result.Failure<ExternalWorkItemsSynced>($"Unable to sync external work items for workspace {request.WorkspaceId} because the workspace does not exist.");
        }

        var syncLog = new WorkItemSyncLog(request.WorkItems.Count);
        var identityScope = new ExternalIdentityScope(request.Connector, workspace.OwnershipInfo.SystemId, request.ConnectionId);
        Dictionary<string, Guid?>? identityMap = null;

        try
        {
            var workProcess = await _workDbContext.WorkProcesses
                .AsNoTracking()
                .FirstOrDefaultAsync(wp => wp.Id == workspace.WorkProcessId, cancellationToken);
            if (workProcess is null)
            {
                _logger.LogWarning("Unable to sync external work items for workspace {WorkspaceId} because the workspace does not have a work process.", workspace.Id);
                return Result.Failure<ExternalWorkItemsSynced>($"Unable to sync external work items for workspace {workspace.Id} because the workspace does not have a work process.");
            }

            var recordTypeIds = await _statusWorkflowDbContext.SchemeRecordTypeIds(workProcess.ExternalProcessId, cancellationToken);
            var workTypes = (await _workDbContext.WorkTypes
                .AsNoTracking()
                .Include(t => t.Level)
                .LinkedTo(recordTypeIds)
                .ToListAsync(cancellationToken))
                .ToHashSet();

            // Without regard to case: a source names a type as its process spells it, and Work keeps one type for
            // every spelling (SyncExternalWorkProcessWorkflowsCommand).
            var workTypeByName = workTypes.ToDictionary(t => t.Name, t => t, StringComparer.OrdinalIgnoreCase);

            // A status is the one the workspace's scheme gives the item's type.
            var statusesResult = await WorkTypeStatuses.Load(
                _statusResolver, workspace.Id, workTypes.Select(t => (t.Id, t.RecordTypeId)), cancellationToken);
            if (statusesResult.IsFailure)
            {
                _logger.LogError("Unable to sync external work items for workspace {WorkspaceId}: {Error}", workspace.Id, statusesResult.Error);
                return Result.Failure<ExternalWorkItemsSynced>(statusesResult.Error);
            }

            var statuses = statusesResult.Value;

            // Resolve every person referenced by this batch to an employee, recording any identity
            // that cannot be resolved so an admin can map it. See ResolveExternalIdentities.
            identityMap = await ResolveExternalIdentities(request, identityScope, cancellationToken);

            await ProcessWorkspaceChanges(workspace, request.WorkItems, workTypeByName, statuses, cancellationToken);

            // Load parents after workspace changes to ensure we have the current state
            var referencedParentIds = request.WorkItems
                .Where(w => w.ParentId.HasValue)
                .Select(w => w.ParentId!.Value)
                .Distinct()
                .ToArray();

            var potentialParents = await LoadPortfolioParentsByExternalIds(
                workspace.OwnershipInfo.SystemId!,
                referencedParentIds,
                cancellationToken);

            var hasIterationMappings = request.IterationMappings != null && request.IterationMappings.Count > 0;

            int chunkSize = 2000;
            var chunks = request.WorkItems.OrderBy(w => w.LastModified).Chunk(chunkSize).ToList();

            var missingParents = new Dictionary<int, int>();
            int c = 1;
            foreach (var chunk in chunks)
            {
                // Query existing work items for this chunk directly instead of loading the workspace navigation collection
                var chunkExternalIds = chunk.Select(x => x.Id).ToArray();
                var existingWorkItems = await _workDbContext.WorkItems
                    .Include(wi => wi.ExtendedProps)
                    .Include(wi => wi.Type)
                        .ThenInclude(t => t.Level)
                    .Where(w => w.Workspace.OwnershipInfo.SystemId == workspace.OwnershipInfo.SystemId)
                    .Where(wi => wi.ExternalId != null && chunkExternalIds.Contains(wi.ExternalId.Value))
                    .ToListAsync(cancellationToken);

                var existingByExternalId = existingWorkItems
                    .Where(wi => wi.ExternalId.HasValue)
                    .ToDictionary(wi => wi.ExternalId!.Value, wi => wi);

                List<WorkItem> newWorkItems = new(chunkSize);

                foreach (var externalWorkItem in chunk)
                {
                    syncLog.ItemRequested(externalWorkItem.Id);

                    if (!workTypeByName.TryGetValue(externalWorkItem.WorkType, out var workType))
                    {
                        if (_logger.IsEnabled(LogLevel.Debug))
                            _logger.LogDebug("Unknown work type {WorkType} for external work item {ExternalId} in workspace {WorkspaceId}.", externalWorkItem.WorkType, externalWorkItem.Id, workspace.Id);
                        syncLog.ItemError(externalWorkItem.LastModified);
                        continue;
                    }

                    var status = statuses.Find(workType.Id, externalWorkItem.WorkStatus);
                    if (status is null)
                    {
                        if (_logger.IsEnabled(LogLevel.Debug))
                            _logger.LogDebug("Unknown work status {WorkStatus} for external work item {ExternalId} in workspace {WorkspaceId}.", externalWorkItem.WorkStatus, externalWorkItem.Id, workspace.Id);
                        syncLog.ItemError(externalWorkItem.LastModified);
                        continue;
                    }

                    IWorkItemParentInfo? parentWorkItemInfo = null;
                    if (externalWorkItem.ParentId.HasValue)
                    {
                        if (!potentialParents.TryGetValue(externalWorkItem.ParentId.Value, out parentWorkItemInfo))
                        {
                            missingParents.TryAdd(externalWorkItem.Id, externalWorkItem.ParentId.Value);
                        }
                        else if (workType.Level is null || (workType.Level.Tier == WorkTypeTier.Portfolio && workType.Level.Order <= parentWorkItemInfo.LevelOrder))
                        {
                            if (_logger.IsEnabled(LogLevel.Debug))
                                _logger.LogDebug("The parent must be a higher level than the work item {ExternalId} in workspace {WorkspaceId}.", externalWorkItem.Id, workspace.Id);
                            parentWorkItemInfo = null;
                        }
                    }

                    existingByExternalId.TryGetValue(externalWorkItem.Id, out var workItem);
                    try
                    {
                        Guid? teamId = null;
                        if (externalWorkItem.TeamId.HasValue)
                        {
                            request.TeamMappings.TryGetValue(externalWorkItem.TeamId.Value, out teamId);
                        }

                        Guid? iterationId = null;
                        if (hasIterationMappings && externalWorkItem.IterationId.HasValue)
                        {
                            if (request.IterationMappings!.TryGetValue(externalWorkItem.IterationId.Value.ToString(), out var mappedIterationId))
                            {
                                iterationId = mappedIterationId;
                            }
                            else
                            {
                                if (_logger.IsEnabled(LogLevel.Debug))
                                    _logger.LogDebug("Unknown iteration mapping for external iteration id {ExternalIterationId} for work item {ExternalId} in workspace {WorkspaceId}.", externalWorkItem.IterationId.Value, externalWorkItem.Id, workspace.Id);
                            }
                        }

                        if (workItem is null)
                        {
                            var employeeIds = ResolveEmployeeIds(externalWorkItem, identityMap);

                            workItem = WorkItem.CreateExternal(
                                workspace,
                                externalWorkItem.Id,
                                externalWorkItem.Title,
                                workType,
                                status,
                                parentWorkItemInfo,
                                teamId,
                                externalWorkItem.Created,
                                employeeIds.CreatedById,
                                externalWorkItem.LastModified,
                                employeeIds.LastModifiedById,
                                employeeIds.AssignedToId,
                                externalWorkItem.Priority,
                                externalWorkItem.StackRank,
                                externalWorkItem.StoryPoints,
                                externalWorkItem.Effort,
                                externalWorkItem.Size,
                                iterationId,
                                externalWorkItem.ActivatedTimestamp,
                                externalWorkItem.DoneTimestamp,
                                // Guid.Empty: the item has no id until the ctor runs, which
                                // rebinds this row to the real one.
                                CreateExtendedPropsIfNeeded(Guid.Empty, externalWorkItem),
                                [.. externalWorkItem.Tags.Select(t => new WorkItemTag(t))]
                            );
                            newWorkItems.Add(workItem);

                            syncLog.ItemCreated();
                        }
                        else
                        {
                            var employeeIds = ResolveEmployeeIds(externalWorkItem, identityMap);

                            workItem.Update(
                                externalWorkItem.Title,
                                workType,
                                status,
                                parentWorkItemInfo,
                                teamId,
                                externalWorkItem.LastModified,
                                employeeIds.LastModifiedById,
                                employeeIds.AssignedToId,
                                externalWorkItem.Priority,
                                externalWorkItem.StackRank,
                                externalWorkItem.StoryPoints,
                                externalWorkItem.Effort,
                                externalWorkItem.Size,
                                iterationId,
                                externalWorkItem.ActivatedTimestamp,
                                externalWorkItem.DoneTimestamp,
                                CreateExtendedPropsIfNeeded(workItem.Id, externalWorkItem),
                                [.. externalWorkItem.Tags.Select(t => new WorkItemTag(t))]
                            );

                            syncLog.ItemUpdated();
                        }
                    }
                    catch (Exception ex)
                    {
                        // One item's failure must not stop the rest of the workspace; it counts as an error. Nothing
                        // needs undoing: WorkItem.Update refuses before it changes anything, and a new item is only
                        // added once it is built.
                        _logger.LogError(ex, "Exception thrown while syncing external work item {ExternalId} in workspace {WorkspaceId} ({WorkspaceName}).", externalWorkItem.Id, workspace.Id, workspace.Name);

                        syncLog.ItemError(externalWorkItem.LastModified);
                        continue;
                    }
                }

                if (newWorkItems.Count > 0)
                {
                    await _workDbContext.WorkItems.AddRangeAsync(newWorkItems, cancellationToken);
                }

                await _workDbContext.SaveChangesAsync(cancellationToken);

                // Release the chunk now it is saved, or a large workspace holds every item it synced.
                //
                // Clear() empties the tracker for the whole message scope — every module interface resolves to
                // the one WaydDbContext. It is safe only while this handler is its scope's sole consumer
                // (dispatched with Send, so Wolverine gives it a fresh scope). If a caller ever shares the scope
                // or stages work before this runs, this silently discards its changes: filter by entity type
                // instead, as the import runner's DetachAppliedEntities does.
                //
                // The null check is for tests, whose fake supplies no tracker.
                _workDbContext.ChangeTracker?.Clear();

                _logger.LogInformation("Synced {ChunkCount} of {TotalChunks} for workspace {WorkspaceId} ({WorkspaceName}).", c++, chunks.Count, workspace.Id, workspace.Name);
            }

            await MapMissingParents(workspace, missingParents, cancellationToken);
            await SyncParentProjectIds(workspace, workTypes, cancellationToken);

            // Last, after every write: a decision made since the identities were resolved has been saved over.
            await ExternalIdentityAttribution.CatchUp(_workDbContext, identityScope, identityMap, _logger, cancellationToken);
        }
        catch (Exception ex) when (identityMap is not null && ex is not OperationCanceledException)
        {
            // Each chunk commits on its own, so the chunks saved before the failure keep what was resolved; a decision
            // made since would stay overwritten until a later sync happened to carry the same people.
            await CatchUpAfterFailure(workspace, identityScope, identityMap, cancellationToken);
            throw;
        }
        finally
        {
            _logger.LogInformation("Synced {Processed} external work items for workspace {WorkspaceId}. Requested: {Requested}, Created: {Created}, Updated: {Updated}, Errors: {Errors}, Last External Id: {LastExternalId}.", syncLog.Processed, workspace.Id, syncLog.Requested, syncLog.Created, syncLog.Updated, syncLog.Errors, syncLog.LastExternalId);
        }

        return new ExternalWorkItemsSynced(syncLog.OldestNotSaved);
    }

    /// <summary>
    /// Runs the attribution catch-up for a sync that failed part way, never letting its own failure hide the sync's.
    /// </summary>
    private async Task CatchUpAfterFailure(Workspace workspace, ExternalIdentityScope identityScope, Dictionary<string, Guid?> identityMap, CancellationToken cancellationToken)
    {
        try
        {
            await ExternalIdentityAttribution.CatchUp(_workDbContext, identityScope, identityMap, _logger, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unable to bring attribution up to date with identity mappings after a failed sync of workspace {WorkspaceId}.", workspace.Id);
        }
    }

    private async Task<Dictionary<int, IWorkItemParentInfo>> LoadPortfolioParentsByExternalIds(
        string systemId,
        int[] externalIds,
        CancellationToken cancellationToken)
    {
        const int batchSize = 1000; // SQL parameter limit optimization

        var parents = new Dictionary<int, IWorkItemParentInfo>(externalIds.Length);

        if (externalIds.Length == 0)
            return parents;

        foreach (var batch in externalIds.Chunk(batchSize))
        {
            var batchParents = await _workDbContext.WorkItems
                .Where(w => w.Workspace.OwnershipInfo.SystemId == systemId)
                .Where(w => w.Type.Level != null && w.Type.Level.Tier == WorkTypeTier.Portfolio)
                .Where(w => w.ExternalId != null && batch.Contains(w.ExternalId.Value))
                .ProjectToType<WorkItemParentInfo>()
                .Where(p => p.ExternalId.HasValue)
                .ToListAsync(cancellationToken);

            foreach (var parent in batchParents)
            {
                parents[parent.ExternalId!.Value] = parent;
            }
        }

        return parents;
    }

    private async Task ProcessWorkspaceChanges(
        Workspace targetWorkspace,
        List<IExternalWorkItem> externalWorkItems,
        Dictionary<string, WorkType> workTypeByName,
        WorkTypeStatuses statuses,
        CancellationToken cancellationToken)
    {
        // Find work items that may have changed workspaces
        var externalIds = externalWorkItems.Select(w => w.Id).ToArray();

        var workItemsInDifferentWorkspace = await _workDbContext.WorkItems
            .Include(wi => wi.Type)
                .ThenInclude(t => t.Level)
            .Where(w => w.Workspace.OwnershipInfo.SystemId == targetWorkspace.OwnershipInfo.SystemId)
            .Where(w => w.WorkspaceId != targetWorkspace.Id)
            .Where(w => w.ExternalId != null && externalIds.Contains(w.ExternalId.Value))
            .ToListAsync(cancellationToken);

        if (workItemsInDifferentWorkspace.Count == 0)
        {
            return;
        }

        _logger.LogInformation("Found {Count} work items that need workspace change to {WorkspaceId}.",
            workItemsInDifferentWorkspace.Count, targetWorkspace.Id);

        var externalWorkItemsById = externalWorkItems.ToDictionary(w => w.Id, w => w);

        foreach (var workItem in workItemsInDifferentWorkspace)
        {
            if (!workItem.ExternalId.HasValue || !externalWorkItemsById.TryGetValue(workItem.ExternalId.Value, out var externalWorkItem))
            {
                continue;
            }

            if (!workTypeByName.TryGetValue(externalWorkItem.WorkType, out var workType))
            {
                _logger.LogWarning("Unknown work type {WorkType} for workspace change of work item {ExternalId}.",
                    externalWorkItem.WorkType, externalWorkItem.Id);
                continue;
            }

            var status = statuses.Find(workType.Id, externalWorkItem.WorkStatus);
            if (status is null)
            {
                _logger.LogWarning("Unknown work status {WorkStatus} for workspace change of work item {ExternalId}.",
                    externalWorkItem.WorkStatus, externalWorkItem.Id);
                continue;
            }

            var result = workItem.ChangeExternalWorkspace(targetWorkspace, workType, status);
            if (result.IsFailure)
            {
                _logger.LogError("Failed to change workspace for external work item {WorkItemId}: {Error}",
                    workItem.Id, result.Error);
                continue;
            }

            _logger.LogInformation("External work item {WorkItemId} (External ID: {ExternalId}) moved to workspace {WorkspaceId}.",
                workItem.Id, workItem.ExternalId, targetWorkspace.Id);
        }

        await _workDbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Completed workspace changes for {Count} work items.", workItemsInDifferentWorkspace.Count);
    }

    private static EmployeeIds ResolveEmployeeIds(
        IExternalWorkItem externalWorkItem,
        Dictionary<string, Guid?> employeesByExternalId)
    {
        return new EmployeeIds(
            Resolve(externalWorkItem.CreatedBy),
            Resolve(externalWorkItem.LastModifiedBy),
            Resolve(externalWorkItem.AssignedTo));

        Guid? Resolve(IExternalUserRef? user) =>
            user is not null && employeesByExternalId.TryGetValue(user.ExternalId, out var id)
                ? id
                : null;
    }

    /// <summary>
    /// Resolves every external identity in the batch to an employee, in three tiers: an admin
    /// decision wins; otherwise the reported address is matched against employees' known work
    /// addresses; otherwise the identity is recorded as unmapped for an admin to resolve.
    /// </summary>
    /// <remarks>
    /// Recording the unresolved ones is the point: otherwise the work item saves with no assignee and
    /// nothing tells an admin there is a person to map.
    /// <para>
    /// The mappings are the outside system's, shared by every connection to it. A mapping this connection recorded
    /// before it knew its system is keyed by the system here, and merged with any other connection's mapping of the
    /// same person.
    /// </para>
    /// <para>
    /// A mapping saved by someone else after it was read here, usually an admin's decision, fails the save on its row
    /// version rather than being overwritten, and the batch's identities are resolved again from fresh rows, where
    /// the decision then wins.
    /// </para>
    /// </remarks>
    private async Task<Dictionary<string, Guid?>> ResolveExternalIdentities(
        SyncExternalWorkItemsCommand request,
        ExternalIdentityScope scope,
        CancellationToken cancellationToken)
    {
        const int maxAttempts = 3;

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await ResolveExternalIdentitiesOnce(request, scope, cancellationToken);
            }
            catch (DbUpdateConcurrencyException) when (attempt < maxAttempts)
            {
                _logger.LogInformation(
                    "External identity mappings on connection {ConnectionId} changed while a work sync resolved them; resolving again (attempt {Attempt} of {MaxAttempts}).",
                    request.ConnectionId, attempt + 1, maxAttempts);

                // The failed save leaves the stale mappings tracked, with the events and audit rows it staged, and
                // the next read would return them unchanged. Clearing the whole tracker is safe because this handler
                // is the only one staging work in its scope, and nothing it loaded before this point is tracked for
                // writing.
                _workDbContext.ChangeTracker?.Clear();
            }
        }
    }

    /// <summary>
    /// One attempt at <see cref="ResolveExternalIdentities"/>: loads, merges and refreshes the batch's mappings and
    /// saves them in one unit of work, which a concurrent change to any of them fails whole.
    /// </summary>
    private async Task<Dictionary<string, Guid?>> ResolveExternalIdentitiesOnce(
        SyncExternalWorkItemsCommand request,
        ExternalIdentityScope scope,
        CancellationToken cancellationToken)
    {
        // One entry per distinct identity. A person appears on many items in a batch; keep the
        // first reference, since every reference to one identity carries the same fields.
        var referenced = new Dictionary<string, IExternalUserRef>(StringComparer.Ordinal);
        foreach (var item in request.WorkItems)
        {
            foreach (var user in new[] { item.CreatedBy, item.LastModifiedBy, item.AssignedTo })
            {
                if (user is not null && !string.IsNullOrWhiteSpace(user.ExternalId))
                    referenced.TryAdd(user.ExternalId, user);
            }
        }

        var resolved = new Dictionary<string, Guid?>(referenced.Count, StringComparer.Ordinal);
        if (referenced.Count == 0)
            return resolved;

        // Batched to avoid very large IN lists (SQL parameter limits).
        const int batchSize = 1000;

        var inScope = scope.Includes();

        async Task<List<ExternalIdentityMapping>> LoadMappings(IEnumerable<string> externalIds)
        {
            var rows = new List<ExternalIdentityMapping>();
            foreach (var batch in externalIds.Chunk(batchSize))
            {
                rows.AddRange(await _workDbContext.ExternalIdentityMappings
                    .Where(inScope)
                    .Where(m => batch.Contains(m.ExternalId))
                    .ToListAsync(cancellationToken));
            }

            return rows;
        }

        var loaded = await LoadMappings(referenced.Keys);
        var loadedIds = new HashSet<string>(loaded.Select(m => m.ExternalId), StringComparer.OrdinalIgnoreCase);

        // Adopt any row the seed migration keyed on an address rather than an identity id. Those
        // rows carry the attribution history that predates this feature; without this, the identity
        // arrives as brand new and every seeded person is listed twice.
        var seedAdoptable = referenced.Values
            .Where(u => !string.IsNullOrWhiteSpace(u.Email) && !loadedIds.Contains(u.ExternalId))
            .ToArray();

        var seedKeys = seedAdoptable.Select(u => u.Email!.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (seedKeys.Length > 0)
        {
            var loadedRowIds = loaded.Select(m => m.Id).ToHashSet();
            loaded.AddRange((await LoadMappings(seedKeys)).Where(m => !loadedRowIds.Contains(m.Id)));
        }

        await using var unitOfWork = await _workDbContext.BeginUnitOfWork(cancellationToken);

        // The merged-away rows are deleted before the kept ones take the system's key (see ExternalIdentityMappingKeying).
        var merge = ExternalIdentityMappingKeying.Merge(loaded, EventActor.Sync(null), _dateTimeProvider.Now);
        if (merge.Merged.Count > 0)
        {
            _workDbContext.ExternalIdentityMappings.RemoveRange(merge.Merged);
            await _workDbContext.SaveChangesAsync(cancellationToken);
        }

        ExternalIdentityMappingKeying.AssignSystem(merge.Kept, scope.SystemId, EventActor.Sync(null), _dateTimeProvider.Now);

        var existingMappings = new Dictionary<string, ExternalIdentityMapping>(referenced.Count, StringComparer.Ordinal);
        var seedByKey = new Dictionary<string, ExternalIdentityMapping>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in merge.Kept)
        {
            if (referenced.ContainsKey(row.ExternalId))
                existingMappings[row.ExternalId] = row;
            else
                seedByKey.TryAdd(row.ExternalId, row);
        }

        if (seedAdoptable.Length > 0)
        {
            // Tracks rows claimed during this pass. Two identities reporting the same address must
            // not collapse onto one row; the first claims it, the rest fall through to normal
            // auto-matching and get their own rows.
            var claimed = new HashSet<Guid>();

            foreach (var user in seedAdoptable)
            {
                if (seedByKey.TryGetValue(user.Email!.Trim(), out var seeded)
                    && claimed.Add(seeded.Id)
                    && seeded.TryAdoptExternalId(user.ExternalId, EventActor.Sync(null), _dateTimeProvider.Now))
                {
                    existingMappings[user.ExternalId] = seeded;
                }
            }
        }

        // Address lookup for the auto-match tier. Only identities that actually reported an
        // address need it, and only those an admin has not already decided.
        var candidateEmails = referenced.Values
            .Where(u => !string.IsNullOrWhiteSpace(u.Email))
            .Where(u => !existingMappings.TryGetValue(u.ExternalId, out var m) || !m.IsAdminDecided)
            .Select(u => u.Email!.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var employeesByEmail = new Dictionary<string, Guid>(candidateEmails.Length, StringComparer.OrdinalIgnoreCase);
        foreach (var batch in candidateEmails.Chunk(batchSize))
        {
            // Matched against every work address, not just the current one: Azure DevOps stamps
            // work items with whatever address the person had at the time, so items predating a
            // tenant or domain move still reference an address they have since left behind.
            // Employee.Email is always present in this collection, so it covers both cases.
            var rows = await _workDbContext.Employees
                .SelectMany(e => e.Emails)
                .Where(e => batch.Contains(e.Email))
                .Select(e => new { e.EmployeeId, e.Email })
                .ToListAsync(cancellationToken);

            foreach (var r in rows)
            {
                employeesByEmail[r.Email.Value] = r.EmployeeId;
            }
        }

        var now = _dateTimeProvider.Now;
        var newMappings = new List<ExternalIdentityMapping>();
        var unmappedCount = 0;

        foreach (var (externalId, user) in referenced)
        {
            Guid? autoMatched = null;
            if (!string.IsNullOrWhiteSpace(user.Email) && employeesByEmail.TryGetValue(user.Email.Trim(), out var employeeId))
                autoMatched = employeeId;

            if (existingMappings.TryGetValue(externalId, out var mapping))
            {
                mapping.RefreshFromSync(user.Email, user.DisplayName, user.Handle, autoMatched, EventActor.Sync(null), now);
                resolved[externalId] = mapping.EmployeeId;

                if (mapping.Status == ExternalIdentityMappingStatus.Unmapped)
                    unmappedCount++;
            }
            else if (autoMatched.HasValue)
            {
                newMappings.Add(ExternalIdentityMapping.CreateAutoMatched(
                    scope, externalId,
                    user.Email, user.DisplayName, user.Handle, autoMatched.Value, EventActor.Sync(null), now));
                resolved[externalId] = autoMatched;
            }
            else
            {
                newMappings.Add(ExternalIdentityMapping.CreateUnmapped(
                    scope, externalId,
                    user.Email, user.DisplayName, user.Handle, EventActor.Sync(null), now));
                resolved[externalId] = null;
                unmappedCount++;
            }
        }

        if (newMappings.Count > 0)
            await _workDbContext.ExternalIdentityMappings.AddRangeAsync(newMappings, cancellationToken);

        await _workDbContext.SaveChangesAsync(cancellationToken);
        await unitOfWork.CommitAsync(cancellationToken);

        if (unmappedCount > 0)
        {
            _logger.LogInformation(
                "{UnmappedCount} of {TotalCount} external identities on connection {ConnectionId} could not be resolved to an employee and are awaiting mapping.",
                unmappedCount, referenced.Count, request.ConnectionId);
        }

        return resolved;
    }

    private static WorkItemExtended? CreateExtendedPropsIfNeeded(Guid workItemId, IExternalWorkItem externalWorkItem)
    {
        return WorkItemExtended.Create(
            workItemId,
            externalWorkItem.ExternalTeamIdentifier,
            externalWorkItem.AssignedTo?.ExternalId,
            externalWorkItem.CreatedBy?.ExternalId,
            externalWorkItem.LastModifiedBy?.ExternalId,
            externalWorkItem.Description,
            externalWorkItem.AcceptanceCriteria,
            externalWorkItem.ReproSteps);
    }

    private async Task MapMissingParents(Workspace workspace, Dictionary<int, int> missingParents, CancellationToken cancellationToken)
    {
        if (_logger.IsEnabled(LogLevel.Debug))
            _logger.LogDebug("Mapping {WorkItemCount} missing parents for workspace {WorkspaceId}.", missingParents.Count, workspace.Id);

        if (missingParents.Count == 0)
        {
            return;
        }

        const int batchSize = 1000; // SQL parameter limit optimization

        var missingParentIds = missingParents.Values.Distinct().ToArray();

        var potentialParents = await LoadPortfolioParentsByExternalIds(
            workspace.OwnershipInfo.SystemId!,
            missingParentIds,
            cancellationToken);

        if (potentialParents.Count == 0)
        {
            if (_logger.IsEnabled(LogLevel.Debug))
                _logger.LogDebug("No potential parents found for missing parent external IDs.");
            return;
        }

        var workItemIdsMissingParents = missingParents.Keys.ToArray();

        if (workItemIdsMissingParents.Length == 0)
            return;

        foreach (var batch in workItemIdsMissingParents.Chunk(batchSize))
        {
            // Load only the work items that have valid parents available
            // This reduces the number of entities loaded when many parents are missing
            var validExternalIds = batch
                .Where(extId => missingParents.TryGetValue(extId, out var parentExtId) && potentialParents.ContainsKey(parentExtId))
                .ToArray();

            if (validExternalIds.Length == 0)
                continue;

            var missingParentWorkItems = await _workDbContext.WorkItems
                .Include(w => w.Type)
                    .ThenInclude(t => t.Level)
                .Where(w => w.WorkspaceId == workspace.Id
                    && w.ExternalId != null
                    && validExternalIds.Contains(w.ExternalId.Value))
                .ToListAsync(cancellationToken);

            foreach (var workItem in missingParentWorkItems)
            {
                if (!workItem.ExternalId.HasValue)
                    continue;

                var missingParentId = missingParents[workItem.ExternalId.Value];

                if (potentialParents.TryGetValue(missingParentId, out var parentInfo))
                {
                    var result = workItem.UpdateParent(parentInfo, workItem.Type);
                    if (result.IsFailure && _logger.IsEnabled(LogLevel.Debug))
                    {
                        if (workItem.ParentId.HasValue)
                        {
                            _logger.LogDebug("Broken parent link for work item {ExternalId} in workspace {WorkspaceId}. {Error}", workItem.ExternalId, workspace.Id, result.Error);
                        }
                        else
                        {
                            _logger.LogDebug("Unable to map parent for work item {ExternalId} in workspace {WorkspaceId}. {Error}", workItem.ExternalId, workspace.Id, result.Error);
                        }
                    }
                }
            }

            if (missingParentWorkItems.Count > 0)
            {
                await _workDbContext.SaveChangesAsync(cancellationToken);
            }
        }
    }

    private async Task SyncParentProjectIds(Workspace workspace, HashSet<WorkType> workTypes, CancellationToken cancellationToken)
    {
        if (_logger.IsEnabled(LogLevel.Debug))
            _logger.LogDebug("Syncing parent project ids for workspace {WorkspaceId}.", workspace.Id);

        if (workTypes.Any(t => t.Level is null))
        {
            _logger.LogError("Unable to sync parent project ids for workspace {WorkspaceId} because one or more work types do not have a level.", workspace.Id);
            return;
        }

        int updateCount = 0;

        // WorkTypeTier.Other tier is not a valid target for project ids
        WorkTypeTier[] tiers = [WorkTypeTier.Portfolio, WorkTypeTier.Requirement, WorkTypeTier.Task];
        var topTierLevelSkipped = false;
        foreach (var tier in tiers)
        {
            var types = workTypes
                .Where(t => t.Level != null && t.Level.Tier == tier)
                .OrderBy(t => t.Level!.Order);

            foreach (var workType in types)
            {
                if (!topTierLevelSkipped)
                {
                    topTierLevelSkipped = true;
                    continue;
                }

                // First, get only the IDs and parent info we need with a lightweight projection query
                // This avoids loading full entities with navigation properties
                var workItemsNeedingUpdate = await _workDbContext.WorkItems
                    .Where(wi => wi.WorkspaceId == workspace.Id
                        && wi.TypeId == workType.Id
                        && wi.Parent != null
                        && wi.ParentProjectId != (wi.Parent.ProjectId ?? wi.Parent.ParentProjectId))
                    .Select(wi => new
                    {
                        wi.Id,
                        wi.ExternalId,
                        ParentInfo = new WorkItemParentInfo
                        {
                            Id = wi.Parent!.Id,
                            ExternalId = wi.Parent.ExternalId,
                            Tier = wi.Parent.Type.Level!.Tier,
                            LevelOrder = wi.Parent.Type.Level.Order,
                            ProjectId = wi.Parent.ProjectId ?? wi.Parent.ParentProjectId
                        }
                    })
                    .AsNoTracking()
                    .ToListAsync(cancellationToken);

                if (workItemsNeedingUpdate.Count == 0)
                    continue;

                // Now load only the entities that need updating (without Parent navigation to avoid circular reference)
                var workItemIds = workItemsNeedingUpdate.Select(x => x.Id).ToArray();
                var workItems = await _workDbContext.WorkItems
                    .Include(wi => wi.Type)
                        .ThenInclude(t => t.Level)
                    .Where(wi => workItemIds.Contains(wi.Id))
                    .ToListAsync(cancellationToken);

                var workItemDict = workItems.ToDictionary(wi => wi.Id);

                int typeUpdateCount = 0;
                foreach (var item in workItemsNeedingUpdate)
                {
                    if (workItemDict.TryGetValue(item.Id, out var workItem))
                    {
                        var result = workItem.UpdateParent(item.ParentInfo, workType);
                        if (result.IsSuccess)
                        {
                            typeUpdateCount++;
                        }
                        else if (_logger.IsEnabled(LogLevel.Debug))
                        {
                            _logger.LogDebug("Unable to update parent project id for work item {ExternalId} in workspace {WorkspaceId}. {Error}",
                                item.ExternalId, workspace.Id, result.Error);
                        }
                    }
                }

                if (typeUpdateCount > 0)
                {
                    await _workDbContext.SaveChangesAsync(cancellationToken);
                    updateCount += typeUpdateCount;

                    if (_logger.IsEnabled(LogLevel.Debug))
                        _logger.LogDebug("Updated {Count} parent project ids for work type {WorkTypeId} in workspace {WorkspaceId}.",
                            typeUpdateCount, workType.Id, workspace.Id);
                }
            }
        }

        if (_logger.IsEnabled(LogLevel.Debug))
            _logger.LogDebug("Synced {UpdateCount} parent project ids for workspace {WorkspaceId}.", updateCount, workspace.Id);
    }

    private sealed record EmployeeIds(Guid? CreatedById, Guid? LastModifiedById, Guid? AssignedToId);

    private sealed record WorkItemSyncLog
    {
        public WorkItemSyncLog(int requested)
        {
            Requested = requested;
        }

        public int Requested { get; init; }
        public int Created { get; private set; }
        public int Updated { get; private set; }
        public int Errors { get; private set; }
        public int Processed => Created + Updated;
        public int? LastExternalId { get; private set; }

        public void ItemRequested(int externalId)
        {
            LastExternalId = externalId;
        }

        public void ItemCreated()
        {
            Created++;
            LastExternalId = null;
        }

        public void ItemUpdated()
        {
            Updated++;
            LastExternalId = null;
        }

        /// <summary>The oldest change among the items skipped; null while none has been.</summary>
        public Instant? OldestNotSaved { get; private set; }

        public void ItemError(Instant lastModified)
        {
            Errors++;
            LastExternalId = null;
            if (OldestNotSaved is null || lastModified < OldestNotSaved)
                OldestNotSaved = lastModified;
        }
    }
}
