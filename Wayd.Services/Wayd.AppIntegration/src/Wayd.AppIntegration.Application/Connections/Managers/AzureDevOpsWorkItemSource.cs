using System.Text.Json;
using Ardalis.GuardClauses;
using NodaTime;
using Wayd.AppIntegration.Application.Connections.Dtos.AzureDevOps;
using Wayd.AppIntegration.Application.Connections.Queries;
using Wayd.AppIntegration.Application.Connections.Queries.AzureDevOps;
using Wayd.AppIntegration.Application.Interfaces;
using Wayd.AppIntegration.Application.Logging;
using Wayd.Common.Application.Interfaces.ExternalWork;
using Wayd.Common.Application.Models;
using Wayd.Common.Application.Requests.WorkManagement.Commands;
using Wayd.Common.Application.Requests.WorkManagement.Queries;
using Wayd.Common.Domain;
using Wayd.Common.Domain.Enums.AppIntegrations;
using Wayd.Integrations.Abstractions;

namespace Wayd.AppIntegration.Application.Connections.Managers;

/// <summary>
/// Adapter that exposes the existing Azure DevOps integration as an <see cref="IWorkItemSource"/>.
/// The runner sees only the connector-neutral surface; AzDO's per-process iteration, team-settings,
/// and "since" lookup all live inside this class.
/// </summary>
public sealed class AzureDevOpsWorkItemSource(
    ILogger<AzureDevOpsWorkItemSource> logger,
    IAzureDevOpsService azureDevOpsService,
    IDispatcher dispatcher,
    IAzureDevOpsInitManager initManager,
    AzureDevOpsWorkProcessSyncTracker workProcessSyncTracker) : IWorkItemSource
{
    public const string TeamSettingsFilterKey = "azdo.teamSettings";

    private static readonly DateTime _minSyncDate = new(1900, 01, 01);

    private readonly ILogger<AzureDevOpsWorkItemSource> _logger = logger;
    private readonly IAzureDevOpsService _azureDevOpsService = azureDevOpsService;
    private readonly IDispatcher _dispatcher = dispatcher;
    private readonly IAzureDevOpsInitManager _initManager = initManager;
    private readonly AzureDevOpsWorkProcessSyncTracker _workProcessSyncTracker = workProcessSyncTracker;

    private SyncableConnectionDescriptor? _descriptor;
    private AzureDevOpsBoardsConnectionConfiguration? _cfg;
    private AzureDevOpsBoardsTeamConfiguration? _teamCfg;

    // Captured during GetSyncPlan() so subsequent per-workspace calls can look up work-process
    // integration state without re-querying. Cleared on Bind().
    private List<AzureDevOpsWorkProcessDto>? _planWorkProcesses;
    // Every project set up in Wayd, paused or not, captured in GetSyncPlan(); cleared on Bind().
    private List<SetUpProject>? _setUpProjects;
    // Work process external ids resolved to a Wayd process in this bind; cleared on Bind().
    private readonly HashSet<Guid> _resolvedWorkProcesses = [];
    // The active Wayd processes of every project set up in Wayd, captured in GetSyncPlan(), and whether
    // the first workspace prepared in this bind has kept them in the engine; cleared on Bind().
    private List<Guid> _setUpProcessIds = [];
    private bool _setUpProcessesSynced;
    private readonly Dictionary<Guid, string[]> _workTypeNames = [];
    // The workspaces whose project gave this bind a full read that returned items, which shows the
    // token reads the project's work items; cleared on Bind().
    private readonly HashSet<Guid> _workspacesReadInFull = [];

    public Connector Connector => Connector.AzureDevOps;

    public Result Bind(SyncableConnectionDescriptor descriptor)
    {
        if (descriptor.Connector != Connector.AzureDevOps)
            return Result.Failure($"AzureDevOpsWorkItemSource cannot bind to connector '{descriptor.Connector}'.");

        if (descriptor.Configuration is not AzureDevOpsBoardsConnectionConfiguration cfg)
            return Result.Failure("Connection configuration is not an AzureDevOpsBoardsConnectionConfiguration.");

        _descriptor = descriptor;
        _cfg = cfg;
        _teamCfg = descriptor.TeamConfiguration as AzureDevOpsBoardsTeamConfiguration;
        _planWorkProcesses = null;
        _setUpProjects = null;
        _resolvedWorkProcesses.Clear();
        _setUpProcessIds = [];
        _setUpProcessesSynced = false;
        _workTypeNames.Clear();
        _workspacesReadInFull.Clear();
        return Result.Success();
    }

    public Task<Result> TestConnection(CancellationToken cancellationToken)
    {
        var ctx = RequireBound();
        return _azureDevOpsService.TestConnection(ctx.Connection);
    }

    public Task<Result<string>> GetSystemId(CancellationToken cancellationToken)
    {
        var ctx = RequireBound();
        return _azureDevOpsService.GetSystemId(ctx.Connection, cancellationToken);
    }

    public Task<Result> RefreshOrganizationConfiguration(Guid syncId, CancellationToken cancellationToken)
    {
        var connectionId = RequireDescriptor().ConnectionId;
        return _initManager.SyncOrganizationConfiguration(connectionId, cancellationToken, syncId);
    }

    public async Task<Result<IReadOnlyList<WorkspaceSyncTarget>>> GetSyncPlan(CancellationToken cancellationToken)
    {
        var connectionId = RequireDescriptor().ConnectionId;

        // Load fresh state so workspace/process integration flags reflect the most recent
        // RefreshOrganizationConfiguration() result.
        var connection = await _dispatcher.Send(new GetAzureDevOpsConnectionQuery(connectionId), cancellationToken);
        if (connection is null)
            return Result.Failure<IReadOnlyList<WorkspaceSyncTarget>>($"Unable to load Azure DevOps connection {connectionId}.");

        // Capture the freshly-loaded work-process list (DTO shape) so subsequent per-workspace
        // calls can look up integration state without re-querying.
        _planWorkProcesses = connection.Configuration.WorkProcesses;
        _setUpProjects = [.. connection.Configuration.Workspaces
            .Where(w => w.IntegrationState is not null)
            .Select(w => new SetUpProject(w.Name, w.IntegrationState!.InternalId))];
        _setUpProcessIds = [.. connection.Configuration.Workspaces
            .Where(w => w.IntegrationState is not null)
            .Select(w => w.WorkProcessId)
            .Where(id => connection.Configuration.WorkProcesses.Any(wp => wp.ExternalId == id && wp.IntegrationState is { IsActive: true }))
            .Distinct()];

        var workspaceTeamsLookup = connection.TeamConfiguration?.WorkspaceTeams is not null
            ? connection.TeamConfiguration.WorkspaceTeams.GroupBy(t => t.WorkspaceId).ToDictionary(g => g.Key, g => g.ToArray())
            : [];

        var targets = new List<WorkspaceSyncTarget>();
        foreach (var workspace in connection.Configuration.Workspaces)
        {
            if (workspace.IntegrationState is null || !workspace.IntegrationState.IsActive)
                continue;

            // A deactivated Wayd work process means its workspaces were deactivated first, which
            // does not reach the workspace's integration state, so those projects are skipped here.
            // A process Wayd does not have yet is still planned: preparing the project sets it up.
            var workProcess = connection.Configuration.WorkProcesses.FirstOrDefault(wp => wp.ExternalId == workspace.WorkProcessId);
            if (workProcess?.IntegrationState is { IsActive: false })
                continue;

            var workspaceTeams = workspaceTeamsLookup.TryGetValue(workspace.ExternalId, out var wt) ? wt : [];
            BuildTeamSettingsAndMappings(workspaceTeams, out var teamSettings, out var teamMappings);
            var teamNames = workspaceTeams.ToDictionary(t => t.TeamId.ToString(), t => t.TeamName);

            var filterPayload = new Dictionary<string, string>
            {
                [TeamSettingsFilterKey] = SerializeGuidNullableGuidMap(teamSettings),
                [TeamMappingsFilterKey] = SerializeGuidNullableGuidMap(teamMappings),
                [TeamNamesFilterKey] = JsonSerializer.Serialize(teamNames),
                [WorkProcessExternalIdFilterKey] = workspace.WorkProcessId.ToString(),
            };

            targets.Add(new WorkspaceSyncTarget(
                ExternalWorkspaceId: workspace.ExternalId,
                InternalWorkspaceId: workspace.IntegrationState.InternalId,
                WorkspaceName: workspace.Name,
                WorkspaceKey: workspace.ExternalId.ToString(),
                Filters: new WorkItemSyncFilters(filterPayload)));
        }

        return Result.Success<IReadOnlyList<WorkspaceSyncTarget>>(targets);
    }

    public async Task<Result> PrepareWorkspaceForItemSync(WorkspaceSyncTarget target, Guid syncId, CancellationToken cancellationToken)
    {
        var ctx = RequireBound();

        var workProcessResult = await ResolveWorkProcess(target, cancellationToken);
        if (workProcessResult.IsFailure)
            return workProcessResult;
        var (workProcessExternalId, readFromSource) = workProcessResult.Value;

        // Sync each work process once per run, whichever connection reaches it first. One created
        // just now was read from Azure DevOps moments ago, so it is marked synced without a repeat; one
        // linked from another connection was not read, so it is synced like any other.
        var firstInRun = _workProcessSyncTracker.TryMarkSynced(syncId, workProcessExternalId);
        if (firstInRun && !readFromSource)
        {
            var processResult = await SyncWorkProcess(ctx, syncId, workProcessExternalId, cancellationToken);
            if (processResult.IsFailure)
                return processResult;
        }

        if (!_setUpProcessesSynced)
        {
            _setUpProcessesSynced = true;
            await SyncOtherSetUpProcesses(ctx, syncId, workProcessExternalId, cancellationToken);
        }

        // The organization refresh moves a workspace to its project's new process only when that
        // process already exists in Wayd; one set up just now is assigned here.
        var assignResult = await _dispatcher.Send(new ChangeExternalWorkspaceWorkProcessCommand(target.InternalWorkspaceId, workProcessExternalId), cancellationToken);
        if (assignResult.IsFailure)
            return assignResult;

        // Work items resolve their statuses through the workspace's scheme, so they cannot sync without it.
        var workflowAssignmentResult = await _dispatcher.Send(new SyncExternalWorkspaceWorkflowAssignmentCommand(target.InternalWorkspaceId), cancellationToken);
        if (workflowAssignmentResult.IsFailure)
        {
            _logger.LogError("Unable to assign workspace {WorkspaceName} its workflow scheme: {Error}", target.WorkspaceName, workflowAssignmentResult.Error);
            return workflowAssignmentResult;
        }

        // Workspace metadata refresh.
        var workspaceResult = await ExternalCallMeasure.MeasureAsync(_logger, "Azdo_Sync_GetWorkspace",
            () => _azureDevOpsService.GetWorkspace(ctx.Connection, target.ExternalWorkspaceId, cancellationToken), syncId);
        if (workspaceResult.IsFailure)
            return workspaceResult.ConvertFailure();

        var updateResult = await _dispatcher.Send(new UpdateExternalWorkspaceCommand(workspaceResult.Value), cancellationToken);
        return updateResult;
    }

    public async Task<Result> SyncIterations(WorkspaceSyncTarget target, string systemId, Guid syncId, CancellationToken cancellationToken)
    {
        var ctx = RequireBound();
        var (teamSettings, teamMappings) = DeserializeTeamMaps(target);

        var iterationsResult = await ExternalCallMeasure.MeasureAsync(_logger, "Azdo_Sync_GetIterations",
            () => _azureDevOpsService.GetIterations(ctx.Connection, target.WorkspaceName, teamSettings, cancellationToken), syncId);
        if (iterationsResult.IsFailure)
            return iterationsResult.ConvertFailure();

        var teamNames = DeserializeTeamNames(target);
        foreach (var iteration in iterationsResult.Value)
        {
            iteration.Metadata.TeamName = iteration.TeamId is { } teamId && teamNames.TryGetValue(teamId, out var name) ? name : null;
        }

        return await _dispatcher.Send(new SyncAzureDevOpsIterationsCommand(systemId, iterationsResult.Value, teamMappings), cancellationToken);
    }

    public async Task<Result<WorkspaceItemsSyncResult>> SyncWorkItems(WorkspaceSyncTarget target, SyncType syncType, Guid syncId, CancellationToken cancellationToken)
    {
        var ctx = RequireBound();
        var (teamSettings, teamMappings) = DeserializeTeamMaps(target);

        var lastChangedDate = _minSyncDate;
        if (syncType == SyncType.Differential)
        {
            // Failing rather than reading from the start: a differential from the start would also ask for every item
            // ever retyped out of the synced set, which only a full sync is meant to skip.
            var watermarkResult = await _dispatcher.Send(new GetWorkItemsSyncWatermarkQuery(target.InternalWorkspaceId), cancellationToken);
            if (watermarkResult.IsFailure)
            {
                _logger.LogError("Unable to read where the item sync of workspace {WorkspaceId} left off: {Error}", target.InternalWorkspaceId, watermarkResult.Error);
                return watermarkResult.ConvertFailure<WorkspaceItemsSyncResult>();
            }

            lastChangedDate = watermarkResult.Value?.ToDateTimeUtc() ?? _minSyncDate;
        }

        var workTypeNamesResult = await ReadWorkTypeNames(target.InternalWorkspaceId, cancellationToken);
        if (workTypeNamesResult.IsFailure)
            return workTypeNamesResult.ConvertFailure<WorkspaceItemsSyncResult>();

        var workTypeNames = workTypeNamesResult.Value;

        int workItems = 0, parents = 0, deps = 0, deleted = 0;
        var hadPartialFailure = false;
        var failureMessages = new List<string>();
        Instant? newestRead = null, oldestNotSaved = null;

        // Work items
        var workItemsResult = await ExternalCallMeasure.MeasureAsync(_logger, "Azdo_Sync_GetWorkItemIds",
            () => _azureDevOpsService.GetWorkItems(ctx.Connection, target.WorkspaceName, lastChangedDate, workTypeNames, teamSettings, cancellationToken), syncId);
        if (workItemsResult.IsFailure)
        {
            _logger.LogError("Failed to retrieve work items for workspace {WorkspaceId}. Error: {Error}", target.InternalWorkspaceId, workItemsResult.Error);
            hadPartialFailure = true;
            failureMessages.Add($"work-items: {workItemsResult.Error}");
        }
        else if (workItemsResult.Value.Count > 0)
        {
            var iterationMappings = await _dispatcher.Send(new GetIterationMappingsQuery(Connector.AzureDevOps, ctx.SystemId), cancellationToken);
            var syncResult = await RunItemStep("work-items-sync", target, () => _dispatcher.Send(new SyncExternalWorkItemsCommand(RequireDescriptor().ConnectionId, Connector.AzureDevOps, target.InternalWorkspaceId, workItemsResult.Value.Batches, teamMappings, iterationMappings), cancellationToken));
            if (syncResult.IsFailure)
            {
                hadPartialFailure = true;
                failureMessages.Add($"work-items-sync: {syncResult.Error}");
            }
            else
            {
                workItems = syncResult.Value.Read;
                newestRead = syncResult.Value.NewestRead;
                oldestNotSaved = syncResult.Value.OldestNotSaved;

                // Items read in full show the token reads the project's work items, which deleting the ones it no longer
                // returns relies on. Counted only once every batch arrived: one refused part way says nothing of the rest.
                if (syncType == SyncType.Full && workItems > 0)
                    _workspacesReadInFull.Add(target.InternalWorkspaceId);
            }
        }

        // Parent link changes (Differential only)
        if (syncType == SyncType.Differential)
        {
            var parentsResult = await ExternalCallMeasure.MeasureAsync(_logger, "Azdo_Sync_GetParentLinkChanges",
                () => _azureDevOpsService.GetParentLinkChanges(ctx.Connection, target.WorkspaceName, lastChangedDate, workTypeNames, cancellationToken), syncId);
            if (parentsResult.IsFailure)
            {
                _logger.LogError("Failed to retrieve parent link changes for workspace {WorkspaceId}. Error: {Error}", target.InternalWorkspaceId, parentsResult.Error);
                hadPartialFailure = true;
                failureMessages.Add($"parents: {parentsResult.Error}");
            }
            else if (parentsResult.Value.Count > 0)
            {
                var syncResult = await RunItemStep("parents-sync", target, () => _dispatcher.Send(new SyncExternalWorkItemParentChangesCommand(target.InternalWorkspaceId, parentsResult.Value), cancellationToken));
                if (syncResult.IsFailure)
                {
                    hadPartialFailure = true;
                    failureMessages.Add($"parents-sync: {syncResult.Error}");
                }
                else
                {
                    parents = parentsResult.Value.Count;
                }
            }
        }

        // Dependency link changes
        var depsResult = await ExternalCallMeasure.MeasureAsync(_logger, "Azdo_Sync_GetDependencyLinkChanges",
            () => _azureDevOpsService.GetDependencyLinkChanges(ctx.Connection, target.WorkspaceName, lastChangedDate, workTypeNames, cancellationToken), syncId);
        if (depsResult.IsFailure)
        {
            _logger.LogError("Failed to retrieve dependency link changes for workspace {WorkspaceId}. Error: {Error}", target.InternalWorkspaceId, depsResult.Error);
            hadPartialFailure = true;
            failureMessages.Add($"deps: {depsResult.Error}");
        }
        else if (depsResult.Value.Count > 0)
        {
            var syncResult = await RunItemStep("deps-sync", target, () => _dispatcher.Send(new SyncExternalWorkItemDependencyChangesCommand(target.InternalWorkspaceId, depsResult.Value), cancellationToken));
            if (syncResult.IsFailure)
            {
                hadPartialFailure = true;
                failureMessages.Add($"deps-sync: {syncResult.Error}");
            }
            else
            {
                deps = depsResult.Value.Count;
            }
        }

        // Deleted work items. A full sync skips items retyped out of the synced set: it holds no
        // watermark, so the query would return every such item the project has ever had. The synced set
        // is the workspace's process, so after a project moves to a process without a type Wayd holds
        // items of, each such item is removed when it next changes: it can no longer be given a status.
        DateTime? typeChangedSince = syncType == SyncType.Full ? null : lastChangedDate;
        var deletedResult = await ExternalCallMeasure.MeasureAsync(_logger, "Azdo_Sync_GetDeletedWorkItemIds",
            () => _azureDevOpsService.GetDeletedWorkItemIds(ctx.Connection, target.WorkspaceName, typeChangedSince, workTypeNames, cancellationToken), syncId);
        if (deletedResult.IsFailure)
        {
            _logger.LogError("Failed to retrieve deleted work item ids for workspace {WorkspaceId}. Error: {Error}", target.InternalWorkspaceId, deletedResult.Error);
            hadPartialFailure = true;
            failureMessages.Add($"deleted: {deletedResult.Error}");
        }
        else if (deletedResult.Value.Length > 0)
        {
            var syncResult = await RunItemStep("deleted-sync", target, () => _dispatcher.Send(new DeleteExternalWorkItemsCommand(SetUpWorkspaceIds(target), deletedResult.Value), cancellationToken));
            if (syncResult.IsFailure)
            {
                hadPartialFailure = true;
                failureMessages.Add($"deleted-sync: {syncResult.Error}");
            }
            else
            {
                deleted = syncResult.Value;
            }
        }

        // Every step reads changes since the same point, so it moves only when all of them succeeded: one that
        // failed reads that window again next time.
        if (!hadPartialFailure && workItemsResult.IsSuccess)
            await RecordWorkItemsSynced(target, workItemsResult.Value.AsOf, newestRead, oldestNotSaved, cancellationToken);

        return Result.Success(new WorkspaceItemsSyncResult(
            WorkItemsProcessed: workItems,
            ParentLinkChangesProcessed: parents,
            DependencyLinkChangesProcessed: deps,
            DeletedWorkItemsProcessed: deleted,
            HadPartialFailure: hadPartialFailure,
            PartialFailureMessage: hadPartialFailure ? string.Join("; ", failureMessages) : null));
    }

    /// <summary>
    /// Runs one of a workspace's item-sync steps. A step that throws counts as that step failing, so the
    /// workspace is degraded rather than failed and its other steps still run.
    /// </summary>
    private async Task<Result> RunItemStep(string step, WorkspaceSyncTarget target, Func<Task<Result>> send)
    {
        try
        {
            return await send();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "The {Step} step threw for workspace {WorkspaceId}.", step, target.InternalWorkspaceId);
            return Result.Failure(ErrorMessages.UnexpectedInRun);
        }
    }

    /// <inheritdoc cref="RunItemStep(string, WorkspaceSyncTarget, Func{Task{Result}})"/>
    private async Task<Result<T>> RunItemStep<T>(string step, WorkspaceSyncTarget target, Func<Task<Result<T>>> send)
    {
        try
        {
            return await send();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "The {Step} step threw for workspace {WorkspaceId}.", step, target.InternalWorkspaceId);
            return Result.Failure<T>(ErrorMessages.UnexpectedInRun);
        }
    }

    /// <summary>
    /// Removes the items Wayd holds in a set-up project that are now in a project no connection to
    /// the organization sets up, and those Azure DevOps no longer returns, such as a destroyed one.
    /// An item moved between two set-up projects is not touched: the new project's sync moves it to
    /// its workspace, and that sync may belong to another connection.
    /// </summary>
    /// <remarks>
    /// With a window, one organization-wide query returns the items changed since then outside the
    /// set-up projects, cut to those Wayd holds. Without one, each item Wayd holds is looked up: an
    /// unbounded window would return every item of every project nobody syncs. Only that lookup
    /// finds an item Azure DevOps no longer returns, which never changes again.
    /// </remarks>
    public async Task<Result<int>> RemoveWorkItemsMovedOut(Instant? changedSince, Guid syncId, CancellationToken cancellationToken)
    {
        var ctx = RequireBound();
        if (_setUpProjects is null)
            return Result.Failure<int>("GetSyncPlan() must be invoked before RemoveWorkItemsMovedOut.");

        if (_setUpProjects.Count == 0)
            return 0;

        var workspaceIds = _setUpProjects.Select(p => p.InternalWorkspaceId).ToArray();
        var heldResult = await _dispatcher.Send(new GetExternalWorkItemIdsQuery(workspaceIds), cancellationToken);
        if (heldResult.IsFailure)
            return heldResult.ConvertFailure<int>();
        if (heldResult.Value.Length == 0)
            return 0;

        var projectNamesResult = await GetProjectNamesSetUpInOrganization(cancellationToken);
        if (projectNamesResult.IsFailure)
            return projectNamesResult.ConvertFailure<int>();
        var projectNames = projectNamesResult.Value;

        int[] movedOut;
        int[] notReturned = [];
        if (changedSince.HasValue)
        {
            var changedResult = await ExternalCallMeasure.MeasureAsync(_logger, "Azdo_Sync_GetWorkItemsChangedOutsideProjects",
                () => _azureDevOpsService.GetIdsOfWorkItemsChangedOutsideProjects(ctx.Connection, projectNames, changedSince.Value.ToDateTimeUtc(), cancellationToken), syncId);
            if (changedResult.IsFailure)
                return changedResult.ConvertFailure<int>();

            movedOut = [.. changedResult.Value.Intersect(heldResult.Value)];
        }
        else
        {
            var checkResult = await ExternalCallMeasure.MeasureAsync(_logger, "Azdo_Sync_CheckWorkItemProjects",
                () => _azureDevOpsService.CheckWorkItemProjects(ctx.Connection, heldResult.Value, projectNames, cancellationToken), syncId);
            if (checkResult.IsFailure)
                return checkResult.ConvertFailure<int>();

            movedOut = checkResult.Value.OutsideProjects;
            notReturned = checkResult.Value.NotReturned;
        }

        var removed = 0;
        if (movedOut.Length > 0)
        {
            var movedOutResult = await _dispatcher.Send(new DeleteExternalWorkItemsCommand(workspaceIds, movedOut), cancellationToken);
            if (movedOutResult.IsFailure)
                return movedOutResult;

            removed += movedOutResult.Value;
        }

        if (notReturned.Length > 0)
        {
            var ownProjectNames = new HashSet<string>(_setUpProjects.Select(p => p.Name), StringComparer.OrdinalIgnoreCase);
            var anotherConnectionSetsUpOtherProjects = projectNames.Any(n => !ownProjectNames.Contains(n));
            var notReturnedResult = await RemoveWorkItemsNotReturned(notReturned, anotherConnectionSetsUpOtherProjects, cancellationToken);
            if (notReturnedResult.IsFailure)
                return notReturnedResult;

            removed += notReturnedResult.Value;
        }

        return removed;
    }

    /// <summary>
    /// Removes the held items Azure DevOps returned nothing for: each was destroyed, is in a recycle
    /// bin, or is where the token cannot read it, and Azure DevOps answers the same for all three.
    /// One that becomes readable again is synced as a new item, with its history, by the next full
    /// read of its project.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Only from a workspace read in full this run with items returned. A token that lost all its
    /// access to a project is answered the same way for every item of it, and would otherwise empty
    /// the project's workspace.
    /// </para>
    /// <para>
    /// Not at all when another connection to the organization sets up a project this one does not:
    /// an item moved there, where this connection's token may not read, waits for that connection's
    /// sync to move it to its workspace.
    /// </para>
    /// </remarks>
    private async Task<Result<int>> RemoveWorkItemsNotReturned(int[] notReturned, bool anotherConnectionSetsUpOtherProjects, CancellationToken cancellationToken)
    {
        var connectionId = RequireDescriptor().ConnectionId;
        if (anotherConnectionSetsUpOtherProjects)
        {
            _logger.LogWarning("Azure DevOps returned nothing for {WorkItemCount} work items held for connection {ConnectionId}. They are kept: another connection to the organization sets up projects this one does not, and may hold them.", notReturned.Length, connectionId);
            return 0;
        }

        if (_workspacesReadInFull.Count == 0)
        {
            _logger.LogWarning("Azure DevOps returned nothing for {WorkItemCount} work items held for connection {ConnectionId}. They are kept: no workspace was read in full this run.", notReturned.Length, connectionId);
            return 0;
        }

        var result = await _dispatcher.Send(new DeleteExternalWorkItemsCommand([.. _workspacesReadInFull], notReturned), cancellationToken);
        if (result.IsFailure)
            return result;

        if (result.Value > 0)
            _logger.LogInformation("Removed {WorkItemCount} work items Azure DevOps no longer returns for connection {ConnectionId}: destroyed, or moved where the connection cannot read them.", result.Value, connectionId);
        if (result.Value < notReturned.Length)
            _logger.LogWarning("Azure DevOps returned nothing for {WorkItemCount} work items held for connection {ConnectionId}, and {RemovedCount} were removed. The rest are kept: their workspaces were not read in full this run.", notReturned.Length, connectionId, result.Value);

        return result;
    }

    /// <summary>
    /// The names of the projects set up by this connection and by every other Azure DevOps
    /// connection to the same organization, paused or inactive included. Another connection's
    /// project counts as synced: its own sync moves an item that arrives there.
    /// </summary>
    private async Task<Result<string[]>> GetProjectNamesSetUpInOrganization(CancellationToken cancellationToken)
    {
        var descriptor = RequireDescriptor();
        var names = new HashSet<string>(_setUpProjects!.Select(p => p.Name), StringComparer.OrdinalIgnoreCase);

        var connections = await _dispatcher.Send(new GetConnectionsQuery(IncludeInactive: true, Type: Connector.AzureDevOps), cancellationToken);
        var siblingIds = (connections ?? [])
            .Where(c => c.Id != descriptor.ConnectionId
                && !string.IsNullOrEmpty(c.SystemId)
                && string.Equals(c.SystemId, descriptor.SystemId, StringComparison.OrdinalIgnoreCase))
            .Select(c => c.Id);

        foreach (var siblingId in siblingIds)
        {
            var sibling = await _dispatcher.Send(new GetAzureDevOpsConnectionQuery(siblingId), cancellationToken);
            if (sibling is null)
                return Result.Failure<string[]>($"Unable to load Azure DevOps connection {siblingId}, which syncs the same organization.");

            names.UnionWith(sibling.Configuration.Workspaces.Where(w => w.IntegrationState is not null).Select(w => w.Name));
        }

        return names.ToArray();
    }

    /// <summary>
    /// Returns one page of the project's reporting revisions, of the workspace's synced work types.
    /// The watermark is Azure DevOps' continuation token.
    /// </summary>
    /// <remarks>
    /// The type filter applies to each revision, so an item that changed into a synced type has
    /// revisions this stream skips; the runner reads them from the item through
    /// <see cref="GetAllRevisions"/>.
    /// </remarks>
    public async Task<Result<WorkItemHistoryBatch>> GetWorkItemHistory(WorkspaceSyncTarget target, string? watermark, CancellationToken cancellationToken)
    {
        var ctx = RequireBound();

        var workTypeNamesResult = await GetWorkTypeNames(target.InternalWorkspaceId, cancellationToken);
        if (workTypeNamesResult.IsFailure)
            return workTypeNamesResult.ConvertFailure<WorkItemHistoryBatch>();

        var revisionsResult = await _azureDevOpsService.GetWorkItemRevisions(ctx.Connection, target.WorkspaceName, watermark, workTypeNamesResult.Value, cancellationToken);
        if (revisionsResult.IsFailure)
            return revisionsResult.ConvertFailure<WorkItemHistoryBatch>();

        var batch = revisionsResult.Value;
        return new WorkItemHistoryBatch(batch.Revisions, batch.ContinuationToken ?? watermark, batch.IsLastBatch);
    }

    /// <inheritdoc />
    public bool ReadsConnectionHistory => true;

    /// <summary>
    /// Returns one page of the organization's reporting revisions, every project's and every type's,
    /// placing each in the target workspace of the project it was made in. The watermark is Azure
    /// DevOps' continuation token.
    /// </summary>
    /// <remarks>
    /// A target's workspace name is its Azure DevOps project name, which every other call uses as well;
    /// Azure DevOps compares project names without regard to case.
    /// </remarks>
    /// <inheritdoc />
    public IReadOnlyCollection<Guid> ConnectionWorkspaceIds => [.. (_setUpProjects ?? []).Select(p => p.InternalWorkspaceId)];

    public async Task<Result<ConnectionHistoryBatch>> GetConnectionWorkItemHistory(IReadOnlyList<WorkspaceSyncTarget> targets, ConnectionHistoryPosition position, CancellationToken cancellationToken)
    {
        var ctx = RequireBound();

        var revisionsResult = await _azureDevOpsService.GetOrganizationWorkItemRevisions(ctx.Connection, position.Watermark, position.Watermark is null ? position.StartAt : null, cancellationToken);
        if (revisionsResult.IsFailure)
            return revisionsResult.ConvertFailure<ConnectionHistoryBatch>();

        var workspaceIds = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        foreach (var target in targets)
            workspaceIds.TryAdd(target.WorkspaceName, target.InternalWorkspaceId);
        foreach (var project in _setUpProjects ?? [])
            workspaceIds.TryAdd(project.Name, project.InternalWorkspaceId);

        var batch = revisionsResult.Value;
        var revisions = batch.Revisions
            .Select(r => new ConnectionWorkItemRevision(
                r.Revision,
                r.ProjectName is not null && workspaceIds.TryGetValue(r.ProjectName, out var workspaceId) ? workspaceId : null))
            .ToList();

        return new ConnectionHistoryBatch(revisions, batch.ContinuationToken ?? position.Watermark, batch.IsLastBatch);
    }

    /// <summary>
    /// Reads each item's revisions from the item itself, which Azure DevOps answers whichever
    /// projects the item was in and whatever its type was.
    /// </summary>
    public async Task<Result<IReadOnlyList<IExternalWorkItemRevision>>> GetAllRevisions(WorkspaceSyncTarget target, IReadOnlyCollection<int> workItemIds, CancellationToken cancellationToken)
    {
        var ctx = RequireBound();

        var result = await _azureDevOpsService.GetRevisionsOfWorkItems(ctx.Connection, workItemIds, cancellationToken);
        return result.IsSuccess
            ? result.Value
            : result.ConvertFailure<IReadOnlyList<IExternalWorkItemRevision>>();
    }

    // ----- helpers -----

    private const string TeamMappingsFilterKey = "azdo.teamMappings";
    private const string WorkProcessExternalIdFilterKey = "azdo.workProcessExternalId";

    /// <summary>Each Azure DevOps team's name by its id, which sprint links are built from.</summary>
    private const string TeamNamesFilterKey = "azdo.teamNames";

    private SyncContext RequireBound()
    {
        if (_descriptor is null || _cfg is null)
            throw new InvalidOperationException("AzureDevOpsWorkItemSource has not been bound. Call Bind(descriptor) before invoking sync methods.");
        return new SyncContext(new AzureDevOpsConnectionContext(_cfg.Organization, _cfg.PersonalAccessToken), _descriptor.SystemId ?? string.Empty);
    }

    /// <summary>
    /// The Wayd workspaces of every project this connection has set up, the target's included. A
    /// deleted or retyped item may still sit in the workspace of a project it left, so deletes
    /// reach all of them.
    /// </summary>
    private Guid[] SetUpWorkspaceIds(WorkspaceSyncTarget target) =>
        [.. (_setUpProjects ?? []).Select(p => p.InternalWorkspaceId).Append(target.InternalWorkspaceId).Distinct()];

    private SyncableConnectionDescriptor RequireDescriptor()
    {
        if (_descriptor is null)
            throw new InvalidOperationException("AzureDevOpsWorkItemSource has not been bound.");
        return _descriptor;
    }

    /// <summary>
    /// Keeps in the engine the processes of the connection's other set-up projects, before any of their items
    /// sync. A workspace's history rebuild resolves revisions its items made in another workspace against that
    /// workspace's process, which on a first sync after an upgrade the engine would otherwise not hold until the
    /// other workspace's turn, and the periods would lose their type and status.
    /// </summary>
    /// <remarks>
    /// Each process still syncs once per run. A failure, by a failed result or an exception, is logged and
    /// forgotten, not charged to this workspace, and the processes after it still sync: the process's own
    /// workspace syncs it again and fails there.
    /// </remarks>
    private async Task SyncOtherSetUpProcesses(SyncContext ctx, Guid syncId, Guid preparedProcessExternalId, CancellationToken cancellationToken)
    {
        foreach (var processExternalId in _setUpProcessIds.Where(id => id != preparedProcessExternalId))
        {
            if (!_workProcessSyncTracker.TryMarkSynced(syncId, processExternalId))
                continue;

            var result = await SyncWorkProcess(ctx, syncId, processExternalId, cancellationToken);
            if (result.IsFailure)
                _logger.LogWarning("Unable to keep work process {WorkProcessExternalId} in the status workflow engine ahead of its projects: {Error}", processExternalId, result.Error);
        }
    }

    /// <summary>
    /// Syncs a work process the run's tracker has just marked synced. A process whose sync fails, by a failed
    /// result or an exception, is forgotten by the tracker so the next workspace on it syncs it again rather
    /// than syncing items against a process the engine does not hold; an exception comes back as a failure.
    /// </summary>
    private async Task<Result> SyncWorkProcess(SyncContext ctx, Guid syncId, Guid workProcessExternalId, CancellationToken cancellationToken)
    {
        Result result;
        try
        {
            result = await ReadAndKeepWorkProcess(ctx, syncId, workProcessExternalId, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Syncing work process {WorkProcessExternalId} threw.", workProcessExternalId);
            result = Result.Failure(ErrorMessages.UnexpectedInRun);
        }

        if (result.IsFailure)
            _workProcessSyncTracker.Forget(syncId, workProcessExternalId);

        return result;
    }

    /// <summary>
    /// Reads a work process from Azure DevOps, updates Wayd's copy of it, and keeps its workflows in the status
    /// workflow engine, from which work items take their statuses.
    /// </summary>
    private async Task<Result> ReadAndKeepWorkProcess(SyncContext ctx, Guid syncId, Guid workProcessExternalId, CancellationToken cancellationToken)
    {
        Guard.Against.Default(workProcessExternalId, nameof(workProcessExternalId));

        var processResult = await ExternalCallMeasure.MeasureAsync(_logger, "Azdo_Sync_GetWorkProcess",
            () => _azureDevOpsService.GetWorkProcess(ctx.Connection, workProcessExternalId, cancellationToken), syncId);
        if (processResult.IsFailure)
            return processResult.ConvertFailure();

        var updateWorkProcessResult = await _dispatcher.Send(new UpdateExternalWorkProcessCommand(processResult.Value), cancellationToken);
        if (updateWorkProcessResult.IsFailure)
            return updateWorkProcessResult;

        // Work items take their statuses from the engine's copy of the process, so without it none can sync.
        var engineResult = await _dispatcher.Send(new SyncExternalWorkProcessWorkflowsCommand(processResult.Value), cancellationToken);
        if (engineResult.IsFailure)
        {
            _logger.LogError("Unable to keep work process {WorkProcessName} in the status workflow engine: {Error}", processResult.Value.Name, engineResult.Error);
            return engineResult;
        }

        return Result.Success();
    }

    /// <summary>
    /// The target project's work process, by its external id. A process this connection has not set up
    /// yet, such as one a project moved to in Azure DevOps, is set up here.
    /// </summary>
    /// <returns>
    /// The process's external id, and whether this call created it from Azure DevOps' current process,
    /// in which case it was read moments ago.
    /// </returns>
    private async Task<Result<(Guid ExternalId, bool ReadFromSource)>> ResolveWorkProcess(WorkspaceSyncTarget target, CancellationToken cancellationToken)
    {
        if (_planWorkProcesses is null)
            return Result.Failure<(Guid, bool)>("GetSyncPlan() must be invoked before PrepareWorkspaceForItemSync.");

        if (!target.Filters.TryGet(WorkProcessExternalIdFilterKey, out var raw) || !Guid.TryParse(raw, out var wpId))
            return Result.Failure<(Guid, bool)>($"WorkspaceSyncTarget for {target.WorkspaceName} is missing AzDO work-process metadata.");

        if (wpId == Guid.Empty)
            return Result.Failure<(Guid, bool)>($"Azure DevOps reports no work process for project {target.WorkspaceName}.");

        if (_resolvedWorkProcesses.Contains(wpId))
            return (wpId, false);

        var workProcess = _planWorkProcesses.FirstOrDefault(wp => wp.ExternalId == wpId);
        if (workProcess?.IntegrationState is { IsActive: true })
        {
            _resolvedWorkProcesses.Add(wpId);
            return (wpId, false);
        }

        var ensureResult = await _initManager.EnsureWorkProcessIntegration(RequireDescriptor().ConnectionId, wpId, cancellationToken);
        if (ensureResult.IsFailure)
            return Result.Failure<(Guid, bool)>($"Unable to set up the work process for project {target.WorkspaceName}. {ensureResult.Error}");

        _resolvedWorkProcesses.Add(wpId);
        return (wpId, ensureResult.Value.ReadFromSource);
    }

    /// <summary>
    /// The workspace's work type names, read once per bind: the history sync asks for them on
    /// every page, and a backfill reads thousands of pages.
    /// </summary>
    private async Task<Result<string[]>> GetWorkTypeNames(Guid workspaceId, CancellationToken cancellationToken)
    {
        if (_workTypeNames.TryGetValue(workspaceId, out var cached))
            return cached;

        var namesResult = await ReadWorkTypeNames(workspaceId, cancellationToken);
        if (namesResult.IsFailure)
            return namesResult;

        _workTypeNames[workspaceId] = namesResult.Value;
        return namesResult;
    }

    /// <summary>
    /// The names of the work types in the workspace's work process, which every work item query names. A failure
    /// when there are none: Azure DevOps reads an empty type filter as every type, so the sync would fetch the
    /// whole project only to skip each item.
    /// </summary>
    private async Task<Result<string[]>> ReadWorkTypeNames(Guid workspaceId, CancellationToken cancellationToken)
    {
        var workTypesResult = await _dispatcher.Send(new GetWorkspaceWorkTypesQuery(workspaceId), cancellationToken);
        if (workTypesResult.IsFailure)
            return workTypesResult.ConvertFailure<string[]>();

        if (workTypesResult.Value.Count == 0)
            return Result.Failure<string[]>($"Workspace {workspaceId} has no work types in its work process, so none of its work items can sync.");

        return workTypesResult.Value.Select(t => t.Name).ToArray();
    }

    /// <summary>
    /// How far a completed item sync can say it has read: every change before the returned point is synced, or null
    /// when it cannot say.
    /// </summary>
    /// <remarks>
    /// The point is when Azure DevOps ran the id query, not the newest change among the items fetched: an item is
    /// fetched after the query, as it is then, so its change time can pass another item's change that came after the
    /// query and is in no result. Only when Azure DevOps does not say when the query ran does the newest change stand
    /// in. It stops before the oldest item the sync could not save, so the next sync reads that item again.
    /// </remarks>
    private static Instant? SyncedThrough(Instant? asOf, Instant? newestRead, Instant? oldestNotSaved)
    {
        var through = asOf ?? newestRead;
        if (through is null || oldestNotSaved is null)
            return through;

        var beforeOldestNotSaved = oldestNotSaved.Value - Duration.Epsilon;
        return beforeOldestNotSaved < through ? beforeOldestNotSaved : through;
    }

    /// <summary>
    /// Records that the workspace's item sync completed every step, so the next differential reads after
    /// <see cref="SyncedThrough"/>. A failure is only logged: the items are synced, and the next sync reads again
    /// from the point already recorded.
    /// </summary>
    private async Task RecordWorkItemsSynced(WorkspaceSyncTarget target, Instant? asOf, Instant? newestRead, Instant? oldestNotSaved, CancellationToken cancellationToken)
    {
        if (oldestNotSaved is not null)
            _logger.LogWarning("Some work items of workspace {WorkspaceId} could not be saved; the next sync reads again from the oldest of them, changed {OldestNotSaved}.", target.InternalWorkspaceId, oldestNotSaved);

        if (SyncedThrough(asOf, newestRead, oldestNotSaved) is not { } syncedThrough)
            return;

        try
        {
            var result = await _dispatcher.Send(new RecordWorkItemsSyncedCommand(target.InternalWorkspaceId, syncedThrough), cancellationToken);
            if (result.IsFailure)
                _logger.LogError("Unable to record that the item sync of workspace {WorkspaceId} read through {SyncedThrough}: {Error}", target.InternalWorkspaceId, syncedThrough, result.Error);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Unable to record that the item sync of workspace {WorkspaceId} read through {SyncedThrough}.", target.InternalWorkspaceId, syncedThrough);
        }
    }

    private static (Dictionary<Guid, Guid?> teamSettings, Dictionary<Guid, Guid?> teamMappings) DeserializeTeamMaps(WorkspaceSyncTarget target)
    {
        target.Filters.TryGet(TeamSettingsFilterKey, out var settingsJson);
        target.Filters.TryGet(TeamMappingsFilterKey, out var mappingsJson);
        return (
            DeserializeGuidNullableGuidMap(settingsJson),
            DeserializeGuidNullableGuidMap(mappingsJson));
    }

    private static Dictionary<Guid, string> DeserializeTeamNames(WorkspaceSyncTarget target)
    {
        if (!target.Filters.TryGet(TeamNamesFilterKey, out var json) || string.IsNullOrWhiteSpace(json))
            return [];

        var names = JsonSerializer.Deserialize<Dictionary<string, string>>(json) ?? [];
        var result = new Dictionary<Guid, string>(names.Count);
        foreach (var (id, name) in names)
        {
            if (Guid.TryParse(id, out var teamId) && !string.IsNullOrWhiteSpace(name))
                result[teamId] = name;
        }

        return result;
    }

    private static string SerializeGuidNullableGuidMap(Dictionary<Guid, Guid?> map)
    {
        if (map.Count == 0)
            return "{}";
        var stringified = map.ToDictionary(kvp => kvp.Key.ToString(), kvp => kvp.Value?.ToString());
        return JsonSerializer.Serialize(stringified);
    }

    private static Dictionary<Guid, Guid?> DeserializeGuidNullableGuidMap(string? json)
    {
        if (string.IsNullOrWhiteSpace(json) || json == "{}")
            return [];
        var stringified = JsonSerializer.Deserialize<Dictionary<string, string?>>(json);
        if (stringified is null)
            return [];
        var result = new Dictionary<Guid, Guid?>(stringified.Count);
        foreach (var kvp in stringified)
        {
            if (!Guid.TryParse(kvp.Key, out var key)) continue;
            Guid? value = Guid.TryParse(kvp.Value, out var v) ? v : null;
            result[key] = value;
        }
        return result;
    }

    private static void BuildTeamSettingsAndMappings(AzureDevOpsWorkspaceTeamDto[] workspaceTeams, out Dictionary<Guid, Guid?> teamSettings, out Dictionary<Guid, Guid?> teamMappings)
    {
        if (workspaceTeams is null || workspaceTeams.Length == 0)
        {
            teamSettings = [];
            teamMappings = [];
            return;
        }

        teamSettings = new(workspaceTeams.Length);
        teamMappings = new(workspaceTeams.Length);
        foreach (var team in workspaceTeams)
        {
            if (team.InternalTeamId is null)
                continue;
            teamSettings[team.TeamId] = team.BoardId;
            teamMappings[team.TeamId] = team.InternalTeamId;
        }
    }

    /// <summary>A project set up in Wayd: its Azure DevOps name and its Wayd workspace.</summary>
    private sealed record SetUpProject(string Name, Guid InternalWorkspaceId);

    private sealed record SyncContext(AzureDevOpsConnectionContext Connection, string SystemId);
}
