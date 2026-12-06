using Wayd.AppIntegration.Application.Connections.Commands;
using Wayd.AppIntegration.Application.Connections.Commands.AzureDevOps;
using Wayd.AppIntegration.Application.Connections.Dtos.AzureDevOps;
using Wayd.AppIntegration.Application.Connections.Queries.AzureDevOps;
using Wayd.AppIntegration.Application.Interfaces;
using Wayd.AppIntegration.Application.Logging;
using Wayd.Common.Application.Interfaces.ExternalWork;
using Wayd.Common.Application.Models;
using Wayd.Common.Application.Requests.WorkManagement.Commands;
using Wayd.Common.Application.Requests.WorkManagement.Queries;
using Wayd.Common.Domain.Enums;
using Wayd.Common.Domain.Enums.AppIntegrations;
using Wayd.Common.Domain.Models;
using Wayd.Common.Models;

namespace Wayd.AppIntegration.Application.Connections.Managers;

public sealed class AzureDevOpsInitManager(ILogger<AzureDevOpsInitManager> logger, IAzureDevOpsService azureDevOpsService, IDispatcher dispatcher) : IAzureDevOpsInitManager
{
    private readonly ILogger<AzureDevOpsInitManager> _logger = logger;
    private readonly IAzureDevOpsService _azureDevOpsService = azureDevOpsService;
    private readonly IDispatcher _dispatcher = dispatcher;

    public async Task<Result> SyncOrganizationConfiguration(Guid connectionId, CancellationToken cancellationToken, Guid? syncId = null)
    {
        var connection = await _dispatcher.Send(new GetAzureDevOpsConnectionQuery(connectionId), cancellationToken);
        if (connection is null)
        {
            _logger.LogError("Unable to find Azure DevOps connection with id {ConnectionId}.", connectionId);
            return Result.Failure($"Unable to find Azure DevOps connection with id {connectionId}.");
        }

        using (_logger.BeginScope(new Dictionary<string, object> { ["ConnectionId"] = connectionId }))
        {
            if (connection.IsValidConfiguration is false)
            {
                _logger.LogError("The configuration for Azure DevOps connection {ConnectionId} is not valid.", connectionId);
                return Result.Failure($"The configuration for connection {connectionId} is not valid.");
            }

            var azdoConnection = new AzureDevOpsConnectionContext(connection.Configuration.Organization, connection.Configuration.PersonalAccessToken);

            var testConnectionResult = await ExternalCallMeasure.MeasureAsync(_logger, "Azdo_SyncOrganizationConfiguration_TestConnection", () => _azureDevOpsService.TestConnection(azdoConnection), syncId);
            if (testConnectionResult.IsFailure)
            {
                _logger.LogError("Unable to connect to Azure DevOps for connection {ConnectionId}. {Error}", connectionId, testConnectionResult.Error);
                return Result.Failure($"Unable to connect to Azure DevOps for connection {connectionId}. {testConnectionResult.Error}");
            }

            // Load Processes
            var workProcessesResult = await ExternalCallMeasure.MeasureAsync(_logger, "Azdo_SyncOrganizationConfiguration_GetWorkProcesses", () => _azureDevOpsService.GetWorkProcesses(azdoConnection, cancellationToken), syncId);
            if (workProcessesResult.IsFailure)
                return workProcessesResult;

            List<AzureDevOpsBoardsWorkProcess> processes = [];
            foreach (var externalProcess in workProcessesResult.Value)
            {
                var process = AzureDevOpsBoardsWorkProcess.Create(externalProcess.Id, externalProcess.Name, externalProcess.Description);
                processes.Add(process);
            }

            // Load Workspaces
            var workspacesResult = await ExternalCallMeasure.MeasureAsync(_logger, "Azdo_SyncOrganizationConfiguration_GetWorkspaces", () => _azureDevOpsService.GetWorkspaces(azdoConnection, cancellationToken), syncId);
            if (workspacesResult.IsFailure)
                return workspacesResult;

            // Build a lookup from workspace ID to its owning work process ID
            var workspaceToProcessLookup = new Dictionary<Guid, Guid>();
            foreach (var process in workProcessesResult.Value)
            {
                foreach (var wsId in process.WorkspaceIds)
                {
                    workspaceToProcessLookup[wsId] = process.Id;
                }
            }

            List<AzureDevOpsBoardsWorkspace> workspaces = [];
            foreach (var externalWorkspace in workspacesResult.Value)
            {
                workspaceToProcessLookup.TryGetValue(externalWorkspace.Id, out var workProcessId);
                var workspace = AzureDevOpsBoardsWorkspace.Create(externalWorkspace.Id, externalWorkspace.Name, externalWorkspace.Description, workProcessId == default ? null : workProcessId);
                workspaces.Add(workspace);
            }

            var existingWorkProcessIntegrationStates = await _dispatcher.Send(new GetIntegrationRegistrationsForWorkProcessesQuery(), cancellationToken);

            // Load Teams
            List<IExternalTeam> teams = [];
            if (workspaces.Count != 0)
            {
                var projectIds = workspaces.Select(w => w.ExternalId).ToArray();
                var teamsResult = await ExternalCallMeasure.MeasureAsync(_logger, "Azdo_SyncOrganizationConfiguration_GetTeams", () => _azureDevOpsService.GetTeams(azdoConnection, projectIds, cancellationToken), syncId);
                if (teamsResult.IsFailure)
                    return teamsResult;

                teams = teamsResult.Value;
            }

            var syncConfigurationResult = await _dispatcher.Send(new SyncAzureDevOpsConnectionConfigurationCommand(connectionId, processes, workspaces, existingWorkProcessIntegrationStates, teams), cancellationToken);

            return syncConfigurationResult;
        }
    }

    public async Task<Result<WorkProcessIntegration>> EnsureWorkProcessIntegration(Guid connectionId, Guid workProcessExternalId, CancellationToken cancellationToken)
    {
        using (_logger.BeginScope(new Dictionary<string, object> { ["ConnectionId"] = connectionId, ["WorkProcessExternalId"] = workProcessExternalId }))
        {
            var connectionResult = await GetValidConnectionDetailsForWorkProcess(connectionId, workProcessExternalId, cancellationToken);
            if (connectionResult.IsFailure)
                return connectionResult.ConvertFailure<WorkProcessIntegration>();

            var connectionWorkProcess = connectionResult.Value.Configuration.WorkProcesses
                .First(wp => wp.ExternalId == workProcessExternalId);
            if (connectionWorkProcess.IntegrationState is not null)
            {
                if (connectionWorkProcess.IntegrationState.IsActive)
                    return Result.Success(new WorkProcessIntegration(connectionWorkProcess.IntegrationState.InternalId, ReadFromSource: false));

                // A Wayd work process can only be deactivated once none of its workspaces are
                // active, so this is an admin's deliberate choice; reactivating it is theirs too.
                _logger.LogWarning("Work process {WorkProcessExternalId} on connection {ConnectionId} is deactivated in Wayd.", workProcessExternalId, connectionId);
                return Result.Failure<WorkProcessIntegration>($"The work process {connectionWorkProcess.Name} is deactivated in Wayd. Activate it under Settings → Work Processes, then try again.");
            }

            // Check if another connection has already created a WorkProcess for this ExternalId.
            // Azure DevOps built-in processes (Agile, Scrum, CMMI, Basic) share the same GUID across
            // all organizations, so we reuse the existing WorkProcess rather than creating a duplicate.
            var existsGlobally = await _dispatcher.Send(new ExternalWorkProcessExistsQuery(workProcessExternalId), cancellationToken);
            if (existsGlobally)
            {
                var existingRegistrations = await _dispatcher.Send(new GetIntegrationRegistrationsForWorkProcessesQuery(workProcessExternalId), cancellationToken);
                var existingRegistration = existingRegistrations.FirstOrDefault();
                if (existingRegistration is null)
                {
                    _logger.LogError("Work process {WorkProcessExternalId} exists but no integration registration was found.", workProcessExternalId);
                    return Result.Failure<WorkProcessIntegration>($"Work process {workProcessExternalId} exists but no integration registration was found.");
                }

                if (!existingRegistration.IntegrationState.IsActive)
                {
                    _logger.LogWarning("Work process {WorkProcessExternalId} for connection {ConnectionId} is deactivated in Wayd.", workProcessExternalId, connectionId);
                    return Result.Failure<WorkProcessIntegration>($"The work process {connectionWorkProcess.Name} is deactivated in Wayd. Activate it under Settings → Work Processes, then try again.");
                }

                _logger.LogInformation("Reusing existing work process {WorkProcessInternalId} for Azure DevOps process {WorkProcessExternalId} on connection {ConnectionId}.", existingRegistration.IntegrationState.InternalId, workProcessExternalId, connectionId);

                var linkResult = await _dispatcher.Send(new UpdateAzureDevOpsWorkProcessIntegrationStateCommand(connectionId, existingRegistration), cancellationToken);

                return linkResult.IsSuccess
                    ? Result.Success(new WorkProcessIntegration(existingRegistration.IntegrationState.InternalId, ReadFromSource: false))
                    : linkResult.ConvertFailure<WorkProcessIntegration>();
            }

            var azdoConnection = new AzureDevOpsConnectionContext(connectionResult.Value.Configuration.Organization, connectionResult.Value.Configuration.PersonalAccessToken);

            var processResult = await ExternalCallMeasure.MeasureAsync(_logger, "EnsureWorkProcessIntegration_GetWorkProcess", () => _azureDevOpsService.GetWorkProcess(azdoConnection, workProcessExternalId, cancellationToken));
            if (processResult.IsFailure)
                return processResult.ConvertFailure<WorkProcessIntegration>();

            // A concurrent setup of the same process fails here on the unique external id; the next attempt
            // links to the winner. Its work types and workflows follow, kept in the status workflow engine.
            var createProcessResult = await _dispatcher.Send(new CreateExternalWorkProcessCommand(Connector.AzureDevOps, processResult.Value), cancellationToken);
            if (createProcessResult.IsFailure)
                return createProcessResult.ConvertFailure<WorkProcessIntegration>();

            var updateIntegrationStateResult = await _dispatcher.Send(new UpdateAzureDevOpsWorkProcessIntegrationStateCommand(connectionId, new IntegrationRegistration<Guid, Guid>(workProcessExternalId, createProcessResult.Value)), cancellationToken);
            if (updateIntegrationStateResult.IsFailure)
                return updateIntegrationStateResult.ConvertFailure<WorkProcessIntegration>();

            // Work items take their statuses from the engine's copy of the process, so without it none can sync.
            var syncWorkflowsResult = await _dispatcher.Send(new SyncExternalWorkProcessWorkflowsCommand(processResult.Value), cancellationToken);
            if (syncWorkflowsResult.IsFailure)
            {
                _logger.LogError("Unable to keep work process {WorkProcessExternalId} in the status workflow engine: {Error}", workProcessExternalId, syncWorkflowsResult.Error);
                return Result.Failure<WorkProcessIntegration>(syncWorkflowsResult.Error);
            }

            return Result.Success(new WorkProcessIntegration(createProcessResult.Value.InternalId, ReadFromSource: true));
        }
    }

    public async Task<Result<Guid>> InitWorkspaceIntegration(Guid connectionId, Guid workspaceExternalId, string workspaceKey, string workspaceName, CancellationToken cancellationToken)
    {
        using (_logger.BeginScope(new Dictionary<string, object> { ["ConnectionId"] = connectionId, ["WorkspaceExternalId"] = workspaceExternalId }))
        {
            var connectionCheckResult = await GetValidConnectionDetailsForWorkspace(connectionId, workspaceExternalId, cancellationToken);
            if (connectionCheckResult.IsFailure)
                return connectionCheckResult.ConvertFailure<Guid>();

            var isDuplicateKey = await _dispatcher.Send(new WorkspaceKeyExistsQuery(workspaceKey), cancellationToken);
            if (isDuplicateKey)
            {
                _logger.LogWarning("Unable to initialize a workspace {WorkspaceExternalId} from Azure DevOps for connection {ConnectionId} because the workspace key {WorkspaceKey} is already in use.", workspaceExternalId, connectionId, workspaceKey);
                return Result.Failure<Guid>($"Unable to initialize a workspace {workspaceExternalId} from Azure DevOps for connection {connectionId} because the workspace key {workspaceKey} is already in use.");
            }

            var importWorkspacesResult = await SyncOrganizationConfiguration(connectionId, cancellationToken);
            if (importWorkspacesResult.IsFailure)
                return importWorkspacesResult.ConvertFailure<Guid>();

            var connectionResult = await GetValidConnectionDetailsForWorkspace(connectionId, workspaceExternalId, cancellationToken);
            if (connectionResult.IsFailure)
                return connectionResult.ConvertFailure<Guid>();

            var systemId = connectionResult.Value.SystemId;
            if (string.IsNullOrWhiteSpace(systemId))
            {
                _logger.LogError("The connection {ConnectionId} is missing systemId.", connectionId);
                return Result.Failure<Guid>("The connection is missing systemId. Please re-sync your connection and try again.");
            }

            var workspace = connectionResult.Value.Configuration.Workspaces.First(w => w.ExternalId == workspaceExternalId);
            if (workspace.IntegrationState is not null)
                return Result.Failure<Guid>($"Project {workspace.Name} is already set up on this connection.");

            // Compared on the full reference, once the refresh above has made sure the connection knows its system.
            var existing = await _dispatcher.Send(new GetExternalWorkspacesQuery(Connector.AzureDevOps, systemId, [workspaceExternalId.ToString()]), cancellationToken);
            if (existing.Count > 0)
            {
                _logger.LogWarning("Unable to set up project {WorkspaceExternalId} on connection {ConnectionId}: Wayd workspace {WorkspaceKey} already corresponds to it.", workspaceExternalId, connectionId, existing[0].Key);
                return Result.Failure<Guid>(existing[0].Ownership == Ownership.Managed
                    ? $"Project {workspace.Name} is already in Wayd as workspace {existing[0].Key}. Take it over instead of setting it up."
                    : ReleasedWorkspaceMessage(existing[0].Key));
            }

            if (workspace.WorkProcessId == Guid.Empty)
            {
                _logger.LogError("Azure DevOps reports no work process for workspace {WorkspaceExternalId} on connection {ConnectionId}.", workspaceExternalId, connectionId);
                return Result.Failure<Guid>($"Azure DevOps reports no work process for project {workspace.Name}.");
            }

            // The Wayd workspace is created against its work process, so the process must exist first.
            var workProcessResult = await EnsureWorkProcessIntegration(connectionId, workspace.WorkProcessId, cancellationToken);
            if (workProcessResult.IsFailure)
                return workProcessResult.ConvertFailure<Guid>();

            var azdoConnection = new AzureDevOpsConnectionContext(connectionResult.Value.Configuration.Organization, connectionResult.Value.Configuration.PersonalAccessToken);

            var workspaceResult = await ExternalCallMeasure.MeasureAsync(_logger, "InitWorkspaceIntegration_GetWorkspace", () => _azureDevOpsService.GetWorkspace(azdoConnection, workspaceExternalId, cancellationToken));
            if (workspaceResult.IsFailure)
                return workspaceResult.ConvertFailure<Guid>();

            var createWorkspaceResult = await _dispatcher.Send(new CreateExternalWorkspaceCommand(Connector.AzureDevOps, systemId, workspaceResult.Value, new WorkspaceKey(workspaceKey), workspaceName), cancellationToken);
            if (createWorkspaceResult.IsFailure)
                return createWorkspaceResult.ConvertFailure<Guid>();

            var updateIntegrationStateResult = await _dispatcher.Send(new UpdateAzureDevOpsWorkspaceIntegrationStateCommand(connectionId, new IntegrationRegistration<Guid, Guid>(workspaceExternalId, createWorkspaceResult.Value)), cancellationToken);
            if (updateIntegrationStateResult.IsFailure)
                return updateIntegrationStateResult.ConvertFailure<Guid>();

            // The process's scheme was assigned to its workspaces before this one existed. Assigned now, the
            // workspace can take items moved into it by another workspace's sync before its own first sync.
            // Not a failure of the setup, which has already created and linked the workspace: its sync
            // assigns it again before syncing any item, and fails there if it still cannot.
            var assignResult = await _dispatcher.Send(new SyncExternalWorkspaceWorkflowAssignmentCommand(createWorkspaceResult.Value.InternalId), cancellationToken);
            if (assignResult.IsFailure)
                _logger.LogWarning("Unable to assign workspace {WorkspaceExternalId} its workflow scheme on setup; its first sync assigns it. {Error}", workspaceExternalId, assignResult.Error);

            return Result.Success(createWorkspaceResult.Value.InternalId);
        }
    }

    public Task<Result<Guid>> TakeOverWorkspaceIntegration(Guid connectionId, Guid workspaceExternalId, CancellationToken cancellationToken)
        => AttachExistingWorkspace(connectionId, workspaceExternalId, adopt: false, cancellationToken);

    public Task<Result<Guid>> AdoptWorkspaceIntegration(Guid connectionId, Guid workspaceExternalId, CancellationToken cancellationToken)
        => AttachExistingWorkspace(connectionId, workspaceExternalId, adopt: true, cancellationToken);

    /// <summary>
    /// Links the connection to the Wayd workspace that already corresponds to one of its projects: taking over a
    /// managed one from the connections that held it, or adopting one an admin released to Wayd.
    /// </summary>
    private async Task<Result<Guid>> AttachExistingWorkspace(Guid connectionId, Guid workspaceExternalId, bool adopt, CancellationToken cancellationToken)
    {
        using (_logger.BeginScope(new Dictionary<string, object> { ["ConnectionId"] = connectionId, ["WorkspaceExternalId"] = workspaceExternalId }))
        {
            var connectionCheckResult = await GetValidConnectionDetailsForWorkspace(connectionId, workspaceExternalId, cancellationToken);
            if (connectionCheckResult.IsFailure)
                return connectionCheckResult.ConvertFailure<Guid>();

            // Confirms the project is still in the organization and that the connection knows its system id.
            var refreshResult = await SyncOrganizationConfiguration(connectionId, cancellationToken);
            if (refreshResult.IsFailure)
                return refreshResult.ConvertFailure<Guid>();

            var connectionResult = await GetValidConnectionDetailsForWorkspace(connectionId, workspaceExternalId, cancellationToken);
            if (connectionResult.IsFailure)
                return connectionResult.ConvertFailure<Guid>();

            var systemId = connectionResult.Value.SystemId;
            if (string.IsNullOrWhiteSpace(systemId))
            {
                _logger.LogError("The connection {ConnectionId} is missing systemId.", connectionId);
                return Result.Failure<Guid>("The connection is missing systemId. Please re-sync your connection and try again.");
            }

            var workspace = connectionResult.Value.Configuration.Workspaces.First(w => w.ExternalId == workspaceExternalId);
            if (workspace.IntegrationState is not null)
                return Result.Failure<Guid>($"Project {workspace.Name} is already set up on this connection.");

            var existing = await _dispatcher.Send(new GetExternalWorkspacesQuery(Connector.AzureDevOps, systemId, [workspaceExternalId.ToString()]), cancellationToken);
            if (existing.Count == 0)
                return Result.Failure<Guid>($"Project {workspace.Name} has no workspace in Wayd to {(adopt ? "adopt" : "take over")}. Set it up instead.");

            if (existing.Count > 1)
            {
                _logger.LogError("Project {WorkspaceExternalId} corresponds to {WorkspaceCount} Wayd workspaces: {WorkspaceKeys}.", workspaceExternalId, existing.Count, existing.Select(w => w.Key));
                return Result.Failure<Guid>($"Project {workspace.Name} corresponds to more than one Wayd workspace ({string.Join(", ", existing.Select(w => w.Key))}), so which to {(adopt ? "adopt" : "take over")} is unclear.");
            }

            var target = existing[0];
            if (!adopt && target.Ownership != Ownership.Managed)
                return Result.Failure<Guid>(ReleasedWorkspaceMessage(target.Key));
            if (adopt && target.Ownership != Ownership.Owned)
                return Result.Failure<Guid>($"Workspace {target.Key} is still synced from Azure DevOps, so it is taken over rather than adopted.");

            if (workspace.WorkProcessId == Guid.Empty)
            {
                _logger.LogError("Azure DevOps reports no work process for workspace {WorkspaceExternalId} on connection {ConnectionId}.", workspaceExternalId, connectionId);
                return Result.Failure<Guid>($"Azure DevOps reports no work process for project {workspace.Name}.");
            }

            var workProcessResult = await EnsureWorkProcessIntegration(connectionId, workspace.WorkProcessId, cancellationToken);
            if (workProcessResult.IsFailure)
                return workProcessResult.ConvertFailure<Guid>();

            // The workspace's system id and process are corrected before the take over, each in its own save. If the
            // take over then fails they stay corrected, under whichever connection still holds the workspace, and a
            // retry skips them. Doing them after it instead would leave a failure syncing under the wrong process,
            // which nothing corrects later.
            if (adopt)
            {
                // Adopted before it is linked: if the link then fails the workspace is managed with no connection, as
                // after its connection was deleted, and a retry takes it over.
                var adoptResult = await _dispatcher.Send(new AdoptExternalWorkspaceCommand(target.Id, Connector.AzureDevOps, systemId, workspaceExternalId.ToString()), cancellationToken);
                if (adoptResult.IsFailure)
                    return adoptResult.ConvertFailure<Guid>();
            }
            else if (target.SystemId is null)
            {
                var setSystemIdResult = await _dispatcher.Send(new SetSystemIdOnExternalWorkspacesCommand([target.Id], Connector.AzureDevOps, systemId), cancellationToken);
                if (setSystemIdResult.IsFailure)
                    return setSystemIdResult.ConvertFailure<Guid>();
            }

            // The project may have changed process while no connection was syncing it.
            if (target.WorkProcessId != workProcessResult.Value.InternalId)
            {
                var changeProcessResult = await _dispatcher.Send(new ChangeExternalWorkspaceWorkProcessCommand(target.Id, workspace.WorkProcessId), cancellationToken);
                if (changeProcessResult.IsFailure)
                    return changeProcessResult.ConvertFailure<Guid>();
            }

            var takeOverResult = await _dispatcher.Send(new TakeOverAzureDevOpsWorkspaceCommand(connectionId, workspaceExternalId, target.Id, target.Key), cancellationToken);
            if (takeOverResult.IsFailure)
                return takeOverResult.ConvertFailure<Guid>();

            return Result.Success(target.Id);
        }
    }

    /// <summary>Why a project whose workspace was released to Wayd is adopted rather than set up or taken over.</summary>
    private static string ReleasedWorkspaceMessage(string workspaceKey) =>
        $"Workspace {workspaceKey} was released to Wayd. Adopt it to sync it from this connection again.";

    private async Task<Result<AzureDevOpsConnectionDetailsDto>> GetValidConnectionDetailsForWorkProcess(Guid connectionId, Guid workProcessExternalId, CancellationToken cancellationToken)
    {
        var result = await GetValidConnectionDetails(connectionId, cancellationToken);
        if (result.IsFailure)
            return result;

        if (result.Value.Configuration.WorkProcesses.All(w => w.ExternalId != workProcessExternalId))
        {
            _logger.LogError("The work process {WorkProcessExternalId} is not linked to connection {ConnectionId}.", workProcessExternalId, connectionId);
            return Result.Failure<AzureDevOpsConnectionDetailsDto>($"The work process {workProcessExternalId} is not linked to connection {connectionId}.");
        }

        return Result.Success(result.Value);
    }

    private async Task<Result<AzureDevOpsConnectionDetailsDto>> GetValidConnectionDetailsForWorkspace(Guid connectionId, Guid workspaceExternalId, CancellationToken cancellationToken)
    {
        var result = await GetValidConnectionDetails(connectionId, cancellationToken);
        if (result.IsFailure)
            return result;

        if (result.Value.Configuration.Workspaces.All(w => w.ExternalId != workspaceExternalId))
        {
            _logger.LogError("The workspace {WorkspaceExternalId} is not linked to connection {ConnectionId}.", workspaceExternalId, connectionId);
            return Result.Failure<AzureDevOpsConnectionDetailsDto>($"The workspace {workspaceExternalId} is not linked to connection {connectionId}.");
        }

        return Result.Success(result.Value);
    }

    private async Task<Result<AzureDevOpsConnectionDetailsDto>> GetValidConnectionDetails(Guid connectionId, CancellationToken cancellationToken)
    {
        var connection = await _dispatcher.Send(new GetAzureDevOpsConnectionQuery(connectionId), cancellationToken);
        if (connection is null)
        {
            _logger.LogError("Unable to find Azure DevOps connection with id {ConnectionId}.", connectionId);
            return Result.Failure<AzureDevOpsConnectionDetailsDto>($"Unable to find Azure DevOps connection with id {connectionId}.");
        }
        else if (connection.IsValidConfiguration is false || connection.IsActive is false)
        {
            _logger.LogError("The configuration for Azure DevOps connection {ConnectionId} is not valid.", connectionId);
            return Result.Failure<AzureDevOpsConnectionDetailsDto>($"The configuration for connection {connectionId} is not valid.");
        }

        return Result.Success(connection);
    }
}
