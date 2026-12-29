using System.Text.Json;
using Wayd.AppIntegration.Application.Connections.Queries;
using Wayd.AppIntegration.Application.Interfaces;
using Wayd.Common.Application.Interfaces.ExternalWork;
using Wayd.Common.Application.Logging;
using Wayd.Common.Application.Requests.WorkManagement.Commands;
using Wayd.Common.Application.Requests.WorkManagement.Queries;
using Wayd.Common.Domain;
using Wayd.Common.Domain.Enums.AppIntegrations;
using Wayd.Integrations.Abstractions;

namespace Wayd.AppIntegration.Application.Connections.Managers;

/// <summary>
/// Generic per-run sync orchestrator. Loops over all active syncable connections, resolves the
/// appropriate <see cref="IWorkItemSource"/> for each via the factory, and walks the source's
/// flat sync plan. Persists a <see cref="SyncRun"/> row per connection per run.
/// </summary>
public sealed class WorkSyncRunner(
    ILogger<WorkSyncRunner> logger,
    IDispatcher dispatcher,
    IWorkItemSourceFactory sourceFactory,
    IAppIntegrationDbContext db,
    IDateTimeProvider clock,
    IEnumerable<ISyncableConnectionDescriptorBuilder> descriptorBuilders) : IWorkSyncRunner
{
    private readonly ILogger<WorkSyncRunner> _logger = logger;
    private readonly IDispatcher _dispatcher = dispatcher;
    private readonly IWorkItemSourceFactory _sourceFactory = sourceFactory;
    private readonly IAppIntegrationDbContext _db = db;
    private readonly IDateTimeProvider _clock = clock;
    private readonly IReadOnlyDictionary<Connector, ISyncableConnectionDescriptorBuilder> _descriptorBuilders = descriptorBuilders.ToDictionary(b => b.Connector);
    // Each item costs a call of its own, so these bound how long one sync spends filling gaps.
    private const int MaxItemsFilledPerSync = 500;
    private const int ItemsFilledPerBatch = 50;
    // Widens each moved-out check back past the previous run's start, so a clock difference with
    // the external system cannot open a gap between two checks. An overlap only repeats a check.
    private static readonly Duration MovedOutCheckOverlap = Duration.FromMinutes(15);

    /// <summary>
    /// How far before the run's start a connection's history stream starts the first time: the workspaces
    /// read their own history to the end in that run, so the stream needs only to overlap it, and the
    /// source's clock may differ from Wayd's. Revisions read twice are skipped as already stored.
    /// </summary>
    private static readonly Duration HistoryStreamSwitchOverOverlap = Duration.FromHours(1);

    private static readonly Action<ILogger, Exception?> _runStarted = LoggerMessage.Define(LogLevel.Information,
        AppEventId.AppIntegration_WorkSyncRunner_RunStarted.ToEventId(),
        "WorkSyncRunner starting");

    private static readonly Action<ILogger, Exception?> _cancellationRequested = LoggerMessage.Define(LogLevel.Information,
        AppEventId.AppIntegration_CancellationRequested.ToEventId(),
        "Cancellation requested. Stopping sync.");

    // The client reads DetailsJson with camelCase keys, as it does every other API payload; this
    // direct Serialize call does not get MVC's naming policy.
    private static readonly JsonSerializerOptions _detailsJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private static readonly Action<ILogger, int, int, Exception?> _runSummary = LoggerMessage.Define<int, int>(LogLevel.Information,
        AppEventId.AppIntegration_WorkSyncRunner_RunSummary.ToEventId(),
        "WorkSyncRunner finished: {SucceededRuns}/{TotalRuns} connection runs succeeded.");

    public async Task<Result> Run(SyncType syncType, SyncTriggerSource trigger, CancellationToken cancellationToken)
    {
        _runStarted(_logger, null);

        var syncId = Guid.CreateVersion7();
        using (_logger.BeginScope(new Dictionary<string, object> { ["SyncId"] = syncId }))
        {
            try
            {
                var connections = await _dispatcher.Send(
                    new GetConnectionsQuery(IncludeInactive: false, Capability: ConnectorCapability.WorkItems),
                    cancellationToken);
                var active = connections
                    .Where(c => c.CanSync == true)
                    .ToList();

                if (active.Count == 0)
                {
                    // No-op runs aren't failures. Scheduled "run all" jobs fire on a cadence
                    // independent of whether any connections exist or are active; returning
                    // Failure here would trip Hangfire's AutomaticRetry and create noise without
                    // ever changing the outcome (still no connections to sync next time).
                    _logger.LogInformation("No active syncable connections found.");
                    return Result.Success();
                }

                int successCount = 0;
                foreach (var connection in active)
                {
                    using (_logger.BeginScope(new Dictionary<string, object> { ["ConnectionId"] = connection.Id }))
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        var connectorEnum = (Connector)connection.Connector.Id;
                        var connectionResult = await RunConnection(connection.Id, connectorEnum, syncType, trigger, syncId, cancellationToken);
                        if (connectionResult.IsSuccess)
                            successCount++;
                    }
                }

                _runSummary(_logger, successCount, active.Count, null);
                return Result.Success();
            }
            catch (OperationCanceledException)
            {
                _cancellationRequested(_logger, null);
                throw;
            }
        }
    }

    public async Task<Result> Run(Guid connectionId, SyncType syncType, SyncTriggerSource trigger, CancellationToken cancellationToken)
    {
        var syncId = Guid.CreateVersion7();
        using (_logger.BeginScope(new Dictionary<string, object> { ["SyncId"] = syncId, ["ConnectionId"] = connectionId }))
        {
            var connection = await _dispatcher.Send(new GetConnectionQuery(connectionId), cancellationToken);
            if (connection is null)
                return Result.Failure($"Connection {connectionId} not found.");

            // Inactive connections must never sync. The controller blocks this at request time;
            // this guard catches any caller that bypasses the controller (recurring Hangfire jobs
            // scheduled with a stale connectionId, direct invocation, etc.).
            if (!connection.IsActive)
                return Result.Failure($"Connection {connectionId} is inactive.");

            var connectorEnum = (Connector)connection.Connector.Id;
            return await RunConnection(connectionId, connectorEnum, syncType, trigger, syncId, cancellationToken);
        }
    }

    private async Task<Result> RunConnection(Guid connectionId, Connector connector, SyncType syncType, SyncTriggerSource trigger, Guid syncId, CancellationToken cancellationToken)
    {
        // Load the typed entity + build a connector-neutral descriptor.
        var descriptorResult = await BuildDescriptor(connectionId, connector, cancellationToken);
        if (descriptorResult.IsFailure)
        {
            _logger.LogWarning("Skipping connection {ConnectionId}: {Error}", connectionId, descriptorResult.Error);
            return Result.Failure(descriptorResult.Error);
        }

        var sourceResult = _sourceFactory.Create(descriptorResult.Value);
        if (sourceResult.IsFailure)
        {
            _logger.LogWarning("Skipping connection {ConnectionId}: {Error}", connectionId, sourceResult.Error);
            return Result.Failure(sourceResult.Error);
        }

        var source = sourceResult.Value;

        var run = SyncRun.Start(connectionId, connector, syncType, trigger, _clock.Now);
        await SyncRunHistory.Add(_db, run, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);

        var workspaceDetails = new List<WorkspaceSyncDetail>();
        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            var refreshResult = await source.RefreshOrganizationConfiguration(syncId, cancellationToken);
            if (refreshResult.IsFailure)
            {
                run.MarkFailed(_clock.Now, $"RefreshOrganizationConfiguration failed: {refreshResult.Error}");
                await SaveRun(run, workspaceDetails, cancellationToken);
                return Result.Failure(refreshResult.Error);
            }

            var planResult = await source.GetSyncPlan(cancellationToken);
            if (planResult.IsFailure)
            {
                run.MarkFailed(_clock.Now, $"GetSyncPlan failed: {planResult.Error}");
                await SaveRun(run, workspaceDetails, cancellationToken);
                return Result.Failure(planResult.Error);
            }

            run.SetWorkspacesPlanned(planResult.Value.Count);

            if (descriptorResult.Value.SystemId is null)
            {
                run.MarkFailed(_clock.Now, "Connection has no SystemId.");
                await SaveRun(run, workspaceDetails, cancellationToken);
                return Result.Failure("Connection has no SystemId.");
            }

            var historyCursor = source.ReadsConnectionHistory
                ? await _db.ConnectionHistoryCursors.FirstOrDefaultAsync(c => c.ConnectionId == connectionId, cancellationToken)
                : null;
            var historyRead = ChooseHistoryRead(source, syncType, historyCursor);
            var historyCaughtUp = new HashSet<Guid>();

            foreach (var target in planResult.Value)
            {
                cancellationToken.ThrowIfCancellationRequested();
                using (_logger.BeginScope(new Dictionary<string, object> { ["WorkspaceId"] = target.InternalWorkspaceId }))
                {
                    var detail = await TryRunWorkspace(source, target, connectionId, descriptorResult.Value.SystemId!, syncType, historyRead, historyCursor, historyCaughtUp, syncId, cancellationToken);
                    workspaceDetails.Add(detail);

                    if (detail.Succeeded)
                    {
                        run.RecordWorkspaceSuccess(detail.WorkItemsProcessed);
                        // A workspace that succeeded overall but had a sub-step failure inside the
                        // source still counts as a degraded run — bump ErrorsCount so dashboards
                        // can flag it without parsing DetailsJson.
                        if (detail.HadPartialFailure)
                            run.RecordError();
                    }
                    else
                    {
                        run.RecordWorkspaceFailure();
                    }
                }
            }

            // After every workspace's items: one that moved between two synced projects has reached its
            // new workspace by now, so only items that left every synced project are removed.
            await RemoveWorkItemsMovedOut(source, run, connectionId, syncType, syncId, cancellationToken);

            // After every workspace's items, and after items that left the connection are gone: the stream
            // stores each revision on its item wherever Wayd now holds it.
            if (historyRead != HistoryRead.PerWorkspace)
            {
                var stream = await SyncConnectionHistory(source, planResult.Value, workspaceDetails, connectionId, historyRead, historyCursor, historyCaughtUp, run.StartedAt, cancellationToken);
                if (stream.Error is not null)
                {
                    _logger.LogError("The work item history stream failed for connection {ConnectionId}: {Error}", connectionId, stream.Error);
                    run.RecordError();
                }
                // Counted only where a workspace's row can say why: a paused workspace's failure is logged, and it
                // reads its own history when it resumes whatever happened here.
                else if (stream.WorkspaceErrors.Keys.Any(id => workspaceDetails.Any(d => d.InternalWorkspaceId == id)))
                {
                    run.RecordError();
                }

                for (var i = 0; i < workspaceDetails.Count; i++)
                {
                    var detail = workspaceDetails[i];
                    if (!detail.Succeeded)
                        continue;

                    var (revisions, periods) = stream.ByWorkspace.GetValueOrDefault(detail.InternalWorkspaceId);
                    var error = stream.Error ?? stream.WorkspaceErrors.GetValueOrDefault(detail.InternalWorkspaceId);
                    workspaceDetails[i] = detail.WithConnectionHistory(revisions, periods, error);
                }
            }

            // After every stream: an item that moved between projects gets what each stream holds, so only
            // what none holds is left to fetch from the item, such as revisions an item made before it moved
            // into a workspace whose history the connection's stream had already read past.
            for (var i = 0; i < workspaceDetails.Count; i++)
            {
                var detail = workspaceDetails[i];
                if (!detail.Succeeded)
                    continue;

                cancellationToken.ThrowIfCancellationRequested();
                var target = planResult.Value.First(t => t.InternalWorkspaceId == detail.InternalWorkspaceId);
                using (_logger.BeginScope(new Dictionary<string, object> { ["WorkspaceId"] = target.InternalWorkspaceId }))
                {
                    var fill = await FillMissingRevisions(source, target, connectionId, cancellationToken);
                    if (fill.Error is not null)
                    {
                        _logger.LogError("Filling missing work item revisions failed for workspace {WorkspaceId}: {Error}", target.InternalWorkspaceId, fill.Error);
                        if (!detail.HadPartialFailure)
                            run.RecordError();
                    }

                    workspaceDetails[i] = detail.WithRevisionFill(fill.RevisionsProcessed, fill.PeriodsWritten, fill.Error);
                }
            }

            var dependenciesResult = await _dispatcher.Send(new ProcessDependenciesCommand(descriptorResult.Value.SystemId!), cancellationToken);
            if (dependenciesResult.IsFailure)
            {
                _logger.LogError("ProcessDependencies failed for connection {ConnectionId}: {Error}", connectionId, dependenciesResult.Error);
                run.RecordError();
            }

            run.MarkSucceeded(_clock.Now);
            await SaveRun(run, workspaceDetails, cancellationToken);
            return Result.Success();
        }
        catch (OperationCanceledException)
        {
            run.MarkCancelled(_clock.Now);
            await SaveRun(run, workspaceDetails, CancellationToken.None);
            throw;
        }
        catch (Exception ex)
        {
            // Recorded on the run, so sync history shows the failure, and the next connection still syncs.
            _logger.LogError(ex, "Unhandled exception while syncing connection {ConnectionId}.", connectionId);
            run.MarkFailed(_clock.Now, ErrorMessages.UnexpectedInRun);
            await SaveRun(run, workspaceDetails, CancellationToken.None);
            return Result.Failure(ErrorMessages.UnexpectedInRun);
        }
    }

    /// <summary>
    /// Syncs one workspace, recording an unexpected exception as that workspace's failure so the
    /// connection's other workspaces still sync.
    /// </summary>
    private async Task<WorkspaceSyncDetail> TryRunWorkspace(IWorkItemSource source, WorkspaceSyncTarget target, Guid connectionId, string systemId, SyncType syncType, HistoryRead historyRead, ConnectionHistoryCursor? historyCursor, ISet<Guid> historyCaughtUp, Guid syncId, CancellationToken cancellationToken)
    {
        try
        {
            return await RunWorkspace(source, target, connectionId, systemId, syncType, historyRead, historyCursor, historyCaughtUp, syncId, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Recorded against this workspace; the connection's other workspaces still sync.
            _logger.LogError(ex, "Unhandled exception while syncing workspace {WorkspaceId}.", target.InternalWorkspaceId);
            return WorkspaceSyncDetail.FromFailure(target, ErrorMessages.UnexpectedInRun);
        }
    }

    /// <summary>
    /// Syncs one workspace: its iterations and items, then its own history unless the connection's stream
    /// covers it. A workspace whose own history it reads through to the end is added to
    /// <paramref name="historyCaughtUp"/>, for the stream to cover from now on.
    /// </summary>
    private async Task<WorkspaceSyncDetail> RunWorkspace(IWorkItemSource source, WorkspaceSyncTarget target, Guid connectionId, string systemId, SyncType syncType, HistoryRead historyRead, ConnectionHistoryCursor? historyCursor, ISet<Guid> historyCaughtUp, Guid syncId, CancellationToken cancellationToken)
    {
        var prepResult = await source.PrepareWorkspaceForItemSync(target, syncId, cancellationToken);
        if (prepResult.IsFailure)
        {
            _logger.LogError("PrepareWorkspaceForItemSync failed for workspace {WorkspaceId}: {Error}", target.InternalWorkspaceId, prepResult.Error);
            return WorkspaceSyncDetail.FromFailure(target, prepResult.Error);
        }

        var iterationsResult = await source.SyncIterations(target, systemId, syncId, cancellationToken);
        if (iterationsResult.IsFailure)
        {
            _logger.LogError("SyncIterations failed for workspace {WorkspaceId}: {Error}", target.InternalWorkspaceId, iterationsResult.Error);
            return WorkspaceSyncDetail.FromFailure(target, iterationsResult.Error);
        }

        // A workspace whose stored statuses must be resolved anew runs in full whatever was asked, until a full
        // sync of it completes.
        var needsFullSync = await _dispatcher.Send(new GetWorkspaceNeedsFullSyncQuery(target.InternalWorkspaceId), cancellationToken);
        if (needsFullSync.IsFailure)
        {
            _logger.LogError("Unable to read the sync state of workspace {WorkspaceId}: {Error}", target.InternalWorkspaceId, needsFullSync.Error);
            return WorkspaceSyncDetail.FromFailure(target, needsFullSync.Error);
        }

        if (needsFullSync.Value && syncType != SyncType.Full)
        {
            _logger.LogInformation("Workspace {WorkspaceId} needs a full sync, so it syncs in full.", target.InternalWorkspaceId);
            syncType = SyncType.Full;
        }

        var itemsResult = await source.SyncWorkItems(target, syncType, syncId, cancellationToken);
        if (itemsResult.IsFailure)
        {
            _logger.LogError("SyncWorkItems failed for workspace {WorkspaceId}: {Error}", target.InternalWorkspaceId, itemsResult.Error);
            return WorkspaceSyncDetail.FromFailure(target, itemsResult.Error);
        }

        // After the items: history is kept only for items Wayd holds, so a new item has to exist
        // before its revisions are applied. A failure here leaves the items synced, so the workspace
        // is degraded rather than failed.
        var items = itemsResult.Value;

        // A workspace marked for a full sync always reads its own history: its rebuild has to follow the read.
        var readsOwnHistory = needsFullSync.Value || historyRead switch
        {
            HistoryRead.PerWorkspace or HistoryRead.SwitchOver => true,
            HistoryRead.ConnectionFromStart => false,
            _ => historyCursor?.Covers(target.InternalWorkspaceId) != true,
        };
        if (!readsOwnHistory)
            return WorkspaceSyncDetail.FromSuccess(target, items, 0, 0);

        var history = await SyncWorkItemHistory(source, target, connectionId, syncType, cancellationToken);
        if (history.Error is null && historyRead != HistoryRead.PerWorkspace)
            historyCaughtUp.Add(target.InternalWorkspaceId);
        // Only the catch-up a workspace was marked for: a later full sync replays onto history already resolved,
        // and rebuilding it would resolve periods anew under state names the source has since renamed.
        if (history.Error is null && needsFullSync.Value)
        {
            history = await RebuildWorkItemHistory(target, connectionId, history, cancellationToken);
        }

        if (history.Error is not null)
        {
            _logger.LogError("Work item history sync failed for workspace {WorkspaceId}: {Error}", target.InternalWorkspaceId, history.Error);
            var message = $"Work item history: {history.Error}";
            items = items with
            {
                HadPartialFailure = true,
                PartialFailureMessage = items.PartialFailureMessage is null ? message : $"{items.PartialFailureMessage}; {message}",
            };
        }

        if (needsFullSync.Value && history.Error is null && !items.HadPartialFailure)
        {
            var completed = await _dispatcher.Send(new CompleteWorkspaceFullSyncCommand(target.InternalWorkspaceId), cancellationToken);
            if (completed.IsFailure)
            {
                _logger.LogError("Unable to record the full sync of workspace {WorkspaceId}: {Error}", target.InternalWorkspaceId, completed.Error);
            }
        }

        return WorkspaceSyncDetail.FromSuccess(target, items, history.RevisionsProcessed, history.PeriodsWritten);
    }

    /// <summary>
    /// Rebuilds the workspace's history from the revisions stored, after its catch-up full sync read them:
    /// replaying skips a revision already stored, so without this a period keeps whatever its revision resolved
    /// to when it was first written.
    /// </summary>
    /// <returns>The history outcome with the rebuild's period count, or with its error.</returns>
    private async Task<HistorySyncOutcome> RebuildWorkItemHistory(WorkspaceSyncTarget target, Guid connectionId, HistorySyncOutcome history, CancellationToken cancellationToken)
    {
        var rebuilt = await _dispatcher.Send(new RebuildWorkItemHistoryCommand(connectionId, target.InternalWorkspaceId), cancellationToken);

        return rebuilt.IsSuccess
            ? history with { PeriodsWritten = rebuilt.Value }
            : history with { Error = $"rebuild: {rebuilt.Error}" };
    }

    /// <summary>
    /// Pulls the workspace's work item history from the source a batch at a time, from the stored
    /// watermark until the source reports its last batch. A full sync replays from the start onto
    /// the history already stored: revisions already applied are skipped, so it fills gaps and
    /// changes nothing it already holds.
    /// </summary>
    /// <returns>
    /// What was applied, counted up to a failure too: each batch is saved as it is applied, so a
    /// backfill that fails part way has still stored what it read.
    /// </returns>
    private async Task<HistorySyncOutcome> SyncWorkItemHistory(IWorkItemSource source, WorkspaceSyncTarget target, Guid connectionId, SyncType syncType, CancellationToken cancellationToken)
    {
        string? watermark;
        bool readToEnd;
        if (syncType == SyncType.Full)
        {
            // A full sync is rare enough that applying its last batch unconditionally costs nothing.
            watermark = null;
            readToEnd = false;
        }
        else
        {
            var cursorResult = await _dispatcher.Send(new GetWorkItemHistoryWatermarkQuery(target.InternalWorkspaceId), cancellationToken);
            if (cursorResult.IsFailure)
                return new HistorySyncOutcome(0, 0, cursorResult.Error);

            (watermark, readToEnd) = cursorResult.Value;
        }

        var revisions = 0;
        var periods = 0;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var batchResult = await source.GetWorkItemHistory(target, watermark, cancellationToken);
            if (batchResult.IsFailure)
                return new HistorySyncOutcome(revisions, periods, batchResult.Error);

            var batch = batchResult.Value;
            var advanced = batch.NextWatermark != watermark;

            // Until the history has been read to the end once, a last batch is applied even when empty:
            // applying it records that, which a workspace already up to date at upgrade would otherwise
            // never do. After that an empty batch that does not advance changes nothing.
            if (batch.Revisions.Count > 0 || advanced || (batch.IsLastBatch && !readToEnd))
            {
                var applyResult = await _dispatcher.Send(
                    new SyncExternalWorkItemHistoryCommand(connectionId, target.InternalWorkspaceId, batch.Revisions, batch.NextWatermark, batch.IsLastBatch),
                    cancellationToken);
                if (applyResult.IsFailure)
                    return new HistorySyncOutcome(revisions, periods, applyResult.Error);

                revisions += batch.Revisions.Count;
                periods += applyResult.Value;
            }

            if (batch.IsLastBatch)
                return new HistorySyncOutcome(revisions, periods, null);

            // A source that stays where it was would be asked for the same batch forever, holding the
            // sync job and every later one queued behind it. Revisions do not count as progress: a
            // repeated batch is skipped as already applied.
            if (!advanced)
                return new HistorySyncOutcome(revisions, periods, "The source returned a batch without advancing its watermark.");

            watermark = batch.NextWatermark;
        }
    }

    /// <summary>
    /// Fetches the revisions the workspace's items are missing from the items themselves. A
    /// workspace's own history covers only revisions made in it, of the types it syncs, so an item
    /// that came from another project or work type has gaps that only the item can fill.
    /// </summary>
    /// <remarks>
    /// Bounded per run so a first sync of a large, much-moved workspace cannot hold the job; the next
    /// sync continues where this one stopped.
    /// </remarks>
    private async Task<HistorySyncOutcome> FillMissingRevisions(IWorkItemSource source, WorkspaceSyncTarget target, Guid connectionId, CancellationToken cancellationToken)
    {
        var outcome = new HistorySyncOutcome(0, 0, null);

        var missingResult = await _dispatcher.Send(new GetWorkItemsMissingRevisionsQuery(target.InternalWorkspaceId, MaxItemsFilledPerSync), cancellationToken);
        if (missingResult.IsFailure)
            return outcome with { Error = missingResult.Error };

        foreach (var workItemIds in missingResult.Value.Chunk(ItemsFilledPerBatch))
        {
            cancellationToken.ThrowIfCancellationRequested();

            var revisionsResult = await source.GetAllRevisions(target, workItemIds, cancellationToken);
            if (revisionsResult.IsFailure)
                return outcome with { Error = revisionsResult.Error };

            // Applied even when nothing came back, so the items are recorded as filled.
            var applyResult = await _dispatcher.Send(
                new SyncExternalWorkItemHistoryCommand(connectionId, target.InternalWorkspaceId, revisionsResult.Value, null, FilledWorkItemIds: workItemIds),
                cancellationToken);
            if (applyResult.IsFailure)
                return outcome with { Error = applyResult.Error };

            outcome = outcome with
            {
                RevisionsProcessed = outcome.RevisionsProcessed + revisionsResult.Value.Count,
                PeriodsWritten = outcome.PeriodsWritten + applyResult.Value,
            };
        }

        return outcome;
    }

    /// <summary>
    /// Removes the connection's items that moved out of every synced workspace, or that the external
    /// system no longer returns. A differential checks what changed since the last run that completed
    /// the check; a full sync, or a connection with no such run, checks every item.
    /// </summary>
    /// <remarks>
    /// The window starts at the last completed check, not at the newest item a workspace holds: a quiet
    /// workspace's newest item can be months old, and the window would then cover months of changes.
    /// </remarks>
    private async Task RemoveWorkItemsMovedOut(IWorkItemSource source, SyncRun run, Guid connectionId, SyncType syncType, Guid syncId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        Instant? changedSince = null;
        if (syncType != SyncType.Full)
        {
            var lastCheckedAt = await _db.SyncRuns
                .Where(r => r.ConnectionId == connectionId && r.MovedOutWorkItemsRemoved != null)
                .OrderByDescending(r => r.StartedAt)
                .Select(r => (Instant?)r.StartedAt)
                .FirstOrDefaultAsync(cancellationToken);
            changedSince = lastCheckedAt?.Minus(MovedOutCheckOverlap);
        }

        Result<int> result;
        try
        {
            result = await source.RemoveWorkItemsMovedOut(changedSince, syncId, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The items are synced by now; a failed cleanup must not fail the run or skip the steps after it.
            _logger.LogError(ex, "Exception thrown removing work items moved out of the synced workspaces for connection {ConnectionId}.", connectionId);
            run.RecordError();
            return;
        }

        if (result.IsFailure)
        {
            _logger.LogError("Removing work items moved out of the synced workspaces failed for connection {ConnectionId}: {Error}", connectionId, result.Error);
            run.RecordError();
            return;
        }

        run.RecordMovedOutWorkItemsRemoved(result.Value);
        if (result.Value > 0)
            _logger.LogInformation("Removed {WorkItemCount} work items that moved out of the synced workspaces, or that the external system no longer returns, for connection {ConnectionId}.", result.Value, connectionId);
    }

    /// <summary>What one workspace's history sync applied, and why it stopped early if it did.</summary>
    private sealed record HistorySyncOutcome(int RevisionsProcessed, int PeriodsWritten, string? Error);

    /// <summary>How a run reads its connection's work item history.</summary>
    private enum HistoryRead
    {
        /// <summary>Each workspace reads its own history: the source cannot read the connection's in one stream.</summary>
        PerWorkspace,

        /// <summary>
        /// The connection's stream has never been read: each workspace reads its own history to the end, then the
        /// stream starts from the run's start, and later runs read only the stream.
        /// </summary>
        SwitchOver,

        /// <summary>
        /// The stream resumes where it left off. A workspace the stream does not cover, such as one newly set up or
        /// resumed after a pause, reads its own history first, from where its own read last stopped.
        /// </summary>
        Connection,

        /// <summary>A full sync: the stream is read from the connection's first revision, for every workspace.</summary>
        ConnectionFromStart,
    }

    /// <summary>
    /// What the connection's history stream applied, by the workspace each revision was stored under; the error
    /// that stopped the stream, if any; and, for each workspace whose revisions it could not store, why.
    /// </summary>
    private sealed record ConnectionHistoryOutcome(
        IReadOnlyDictionary<Guid, (int Revisions, int Periods)> ByWorkspace,
        string? Error,
        IReadOnlyDictionary<Guid, string> WorkspaceErrors);

    /// <summary>How this run reads history: per workspace, through the stream, or the stream from its start.</summary>
    private static HistoryRead ChooseHistoryRead(IWorkItemSource source, SyncType syncType, ConnectionHistoryCursor? cursor)
    {
        if (!source.ReadsConnectionHistory)
            return HistoryRead.PerWorkspace;

        if (syncType == SyncType.Full)
            return HistoryRead.ConnectionFromStart;

        return cursor is not null ? HistoryRead.Connection : HistoryRead.SwitchOver;
    }

    /// <summary>
    /// Reads the connection's history stream from where it left off until the source reports its last batch,
    /// storing each revision under the workspace of the project it was made in, and saving the stream's
    /// watermark after each batch. A revision made outside every workspace of the connection, such as in an
    /// Azure DevOps project not set up, is stored under the connection's workspace that holds its item; one of
    /// an item none of them holds is dropped.
    /// </summary>
    /// <remarks>
    /// Revisions already stored are skipped, so a batch read again after a failure changes nothing it applied.
    /// A workspace whose revisions cannot be stored is left out of the rest of the run and of the stream's
    /// coverage, so it reads its own history again next time; the other workspaces carry on. So is a workspace
    /// whose own sync failed in this run, since the stream skips revisions of items it has not synced yet.
    /// Coverage is saved with each move of the watermark, so the stream never passes revisions a workspace
    /// failed to store while still covering it.
    /// <para>
    /// A full sync replays the stream from the start without moving the cursor, then sets it to where the
    /// replay ended and covers, and records as read to the end, every workspace that synced. One that fails
    /// part way leaves the cursor where it was, so the next sync resumes from there and nothing is lost.
    /// </para>
    /// </remarks>
    private async Task<ConnectionHistoryOutcome> SyncConnectionHistory(
        IWorkItemSource source,
        IReadOnlyList<WorkspaceSyncTarget> targets,
        IReadOnlyList<WorkspaceSyncDetail> details,
        Guid connectionId,
        HistoryRead historyRead,
        ConnectionHistoryCursor? cursor,
        IReadOnlySet<Guid> caughtUp,
        Instant runStarted,
        CancellationToken cancellationToken)
    {
        var byWorkspace = new Dictionary<Guid, (int Revisions, int Periods)>();
        var workspaceErrors = new Dictionary<Guid, string>();
        var planned = targets.Select(t => t.InternalWorkspaceId).ToHashSet();
        var failedThisRun = details.Where(d => !d.Succeeded).Select(d => d.InternalWorkspaceId).ToHashSet();
        var connectionWorkspaceIds = source.ConnectionWorkspaceIds;
        var covering = new HashSet<Guid>(caughtUp);
        var replaying = historyRead == HistoryRead.ConnectionFromStart;

        // A workspace left out of this run, such as a paused one, misses what the stream reads for items it
        // does not hold yet, so it reads its own history once it is back.
        void UpdateCoverage(ConnectionHistoryCursor c)
        {
            c.Cover(covering.Where(id => !workspaceErrors.ContainsKey(id) && !failedThisRun.Contains(id)));
            c.Uncover([.. workspaceErrors.Keys, .. failedThisRun, .. c.CoveredWorkspaceIds.Where(id => !planned.Contains(id))]);
        }

        var position = historyRead switch
        {
            HistoryRead.ConnectionFromStart => ConnectionHistoryPosition.FromStart,
            HistoryRead.Connection when cursor is not null => new ConnectionHistoryPosition(cursor.Watermark, null),
            _ => new ConnectionHistoryPosition(null, runStarted - HistoryStreamSwitchOverOverlap),
        };

        string? error = null;
        try
        {
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var batchResult = await source.GetConnectionWorkItemHistory(targets, position, cancellationToken);
                if (batchResult.IsFailure)
                {
                    error = batchResult.Error;
                    break;
                }

                var batch = batchResult.Value;

                var unplaced = batch.Revisions.Where(r => r.WorkspaceId is null).Select(r => r.Revision.WorkItemId).Distinct().ToList();
                IReadOnlyDictionary<int, Guid> holders = new Dictionary<int, Guid>();
                if (unplaced.Count > 0)
                {
                    var holdersResult = await _dispatcher.Send(new GetWorkItemWorkspacesQuery(connectionWorkspaceIds, unplaced), cancellationToken);
                    if (holdersResult.IsFailure)
                    {
                        error = holdersResult.Error;
                        break;
                    }
                    holders = holdersResult.Value;
                }

                var groups = batch.Revisions
                    .Select(r => (r.Revision, WorkspaceId: r.WorkspaceId ?? (holders.TryGetValue(r.Revision.WorkItemId, out var holder) ? holder : (Guid?)null)))
                    .Where(r => r.WorkspaceId is { } id && !workspaceErrors.ContainsKey(id))
                    .GroupBy(r => r.WorkspaceId!.Value);

                foreach (var group in groups)
                {
                    var revisions = group.Select(r => r.Revision).ToList();
                    var applied = await ApplyStreamRevisions(connectionId, group.Key, revisions, cancellationToken);
                    if (applied.IsFailure)
                    {
                        _logger.LogError("The work item history stream could not store revisions for workspace {WorkspaceId}; it will read its own history next sync: {Error}", group.Key, applied.Error);
                        workspaceErrors[group.Key] = applied.Error;
                        continue;
                    }

                    var (count, periods) = byWorkspace.GetValueOrDefault(group.Key);
                    byWorkspace[group.Key] = (count + revisions.Count, periods + applied.Value);
                }

                var advanced = batch.NextWatermark is not null && batch.NextWatermark != position.Watermark;
                if (advanced)
                {
                    position = new ConnectionHistoryPosition(batch.NextWatermark, null);
                    if (!replaying)
                    {
                        cursor = MoveCursor(cursor, connectionId, batch.NextWatermark!);
                        UpdateCoverage(cursor);
                        await _db.SaveChangesAsync(cancellationToken);
                    }
                }

                if (batch.IsLastBatch)
                    break;

                // As for a workspace's own history: a source that stays where it was would be asked forever.
                if (!advanced)
                {
                    error = "The source returned a batch without advancing its watermark.";
                    break;
                }
            }

            if (error is null && replaying)
            {
                var synced = details.Where(d => d.Succeeded && !workspaceErrors.ContainsKey(d.InternalWorkspaceId)).Select(d => d.InternalWorkspaceId).ToList();
                covering.UnionWith(synced);
                foreach (var workspaceId in synced)
                {
                    var readToEnd = await _dispatcher.Send(
                        new SyncExternalWorkItemHistoryCommand(connectionId, workspaceId, [], null, IsLastBatch: true, ConnectionWide: true),
                        cancellationToken);
                    if (readToEnd.IsFailure)
                    {
                        _logger.LogError("Unable to record the work item history of workspace {WorkspaceId} as read to the end: {Error}", workspaceId, readToEnd.Error);
                        workspaceErrors[workspaceId] = readToEnd.Error;
                    }
                }

                if (position.Watermark is { } end)
                    cursor = MoveCursor(cursor, connectionId, end);
            }

            if (cursor is not null)
            {
                UpdateCoverage(cursor);
                await _db.SaveChangesAsync(cancellationToken);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Contained like a workspace's own failure: the items are synced and the links still run.
            _logger.LogError(ex, "Unhandled exception while reading the work item history stream of connection {ConnectionId}.", connectionId);
            error = ErrorMessages.UnexpectedInRun;
        }

        return new ConnectionHistoryOutcome(byWorkspace, error, workspaceErrors);
    }

    /// <summary>
    /// Stores one workspace's revisions from a stream batch. An exception is returned as a failure, so it is
    /// contained to that workspace like any other: the handler runs in its own scope, so it leaves nothing
    /// pending in the runner's.
    /// </summary>
    private async Task<Result<int>> ApplyStreamRevisions(Guid connectionId, Guid workspaceId, List<IExternalWorkItemRevision> revisions, CancellationToken cancellationToken)
    {
        try
        {
            return await _dispatcher.Send(
                new SyncExternalWorkItemHistoryCommand(connectionId, workspaceId, revisions, null, ConnectionWide: true),
                cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Unhandled exception while storing work item history stream revisions for workspace {WorkspaceId}.", workspaceId);
            return Result.Failure<int>(ErrorMessages.UnexpectedInRun);
        }
    }

    /// <summary>Moves the connection's cursor to <paramref name="watermark"/>, starting it when there is none.</summary>
    private ConnectionHistoryCursor MoveCursor(ConnectionHistoryCursor? cursor, Guid connectionId, string watermark)
    {
        if (cursor is null)
        {
            cursor = ConnectionHistoryCursor.Create(connectionId, watermark, _clock.Now);
            _db.ConnectionHistoryCursors.Add(cursor);
        }
        else
        {
            cursor.Advance(watermark, _clock.Now);
        }

        return cursor;
    }

    private Task<Result<SyncableConnectionDescriptor>> BuildDescriptor(Guid connectionId, Connector connector, CancellationToken cancellationToken)
    {
        if (!_descriptorBuilders.TryGetValue(connector, out var builder))
            return Task.FromResult(Result.Failure<SyncableConnectionDescriptor>(
                $"No ISyncableConnectionDescriptorBuilder registered for connector '{connector}'."));

        return builder.Build(connectionId, cancellationToken);
    }

    private async Task SaveRun(SyncRun run, List<WorkspaceSyncDetail> details, CancellationToken cancellationToken)
    {
        if (details.Count > 0)
        {
            try
            {
                run.SetDetails(JsonSerializer.Serialize(details, _detailsJsonOptions));
            }
            catch (Exception ex)
            {
                // The details are diagnostics; the run's outcome is still saved without them.
                _logger.LogWarning(ex, "Failed to serialize per-workspace details for SyncRun {SyncRunId}.", run.Id);
            }
        }

        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            // Sync history is bookkeeping: the sync's outcome is already decided, and a throw here would make
            // Hangfire's retry run the whole sync again.
            _logger.LogError(ex, "Failed to persist SyncRun {SyncRunId} updates.", run.Id);
        }
    }

}
