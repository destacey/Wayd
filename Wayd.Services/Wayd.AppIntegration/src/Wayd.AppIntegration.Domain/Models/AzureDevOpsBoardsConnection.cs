using Wayd.AppIntegration.Domain.Interfaces;
using Wayd.Common.Application.Interfaces.ExternalWork;
using Wayd.Common.Domain.Enums.AppIntegrations;
using Wayd.Common.Domain.Events.AppIntegration;
using Wayd.Common.Domain.Models;
using Wayd.Common.Extensions;

namespace Wayd.AppIntegration.Domain.Models;

public sealed class AzureDevOpsBoardsConnection : Connection<AzureDevOpsBoardsConnectionConfiguration>, ISyncableConnection
{
#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider declaring as nullable.
    private AzureDevOpsBoardsConnection() { }
#pragma warning restore CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider declaring as nullable.

    private AzureDevOpsBoardsConnection(string name, string? description, string? systemId, AzureDevOpsBoardsConnectionConfiguration configuration, bool configurationIsValid, AzureDevOpsBoardsTeamConfiguration? teamConfiguration)
    {
        Name = name;
        Description = description;
        SystemId = systemId;
        Connector = Connector.AzureDevOps;
        Configuration = Guard.Against.Null(configuration, nameof(Configuration));
        IsValidConfiguration = configurationIsValid;
        TeamConfiguration = teamConfiguration ?? AzureDevOpsBoardsTeamConfiguration.CreateEmpty();
    }

    public override AzureDevOpsBoardsConnectionConfiguration Configuration { get; protected set; }

    public AzureDevOpsBoardsTeamConfiguration TeamConfiguration { get; private set; }

    // ISyncableConnection implementation
    public string? SystemId
    {
        get;
        private set => field = value?.Trim();
    }

    public bool CanSync => IsActive
        && IsValidConfiguration
        && HasActiveIntegrationObjects;

    // Projects are what a sync reads; a set-up process with no syncing project gives it nothing to do.
    public override bool HasActiveIntegrationObjects => IsValidConfiguration
        && Configuration.Workspaces.Any(w => w.IntegrationIsActive);

    /// <summary>Applies an administrator's edit, refusing one that sends the kept token to another organization.</summary>
    /// <remarks>
    /// Once the connection knows its organization's id, a new organization name is accepted only when it reports
    /// that same id, as a renamed organization does; any other organization is another system.
    /// </remarks>
    /// <param name="personalAccessToken">The new token, or null to keep the stored one.</param>
    /// <param name="organizationSystemId">The id <paramref name="organization"/> reported, or null when it could not be reached.</param>
    public Result Update(string name, string? description, string organization, string? personalAccessToken, string? organizationSystemId, bool configurationIsValid, EventActor actor, Instant timestamp)
    {
        Guard.Against.Null(Configuration, nameof(Configuration));

        var newName = Guard.Against.NullOrWhiteSpace(name, nameof(name)).Trim();
        var newDescription = description?.NullIfWhiteSpacePlusTrim();
        var newOrganization = Guard.Against.NullOrWhiteSpace(organization, nameof(organization)).Trim();
        var newPersonalAccessToken = personalAccessToken is null
            ? Configuration.PersonalAccessToken
            : Guard.Against.NullOrWhiteSpace(personalAccessToken, nameof(personalAccessToken)).Trim();

        var scopeResult = CheckCredentialsFor(newOrganization, personalAccessToken);
        if (scopeResult.IsFailure)
            return scopeResult;

        if (!string.IsNullOrWhiteSpace(SystemId)
            && !string.Equals(Configuration.Organization, newOrganization, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(SystemId, organizationSystemId?.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return Result.Failure(organizationSystemId is null
                ? $"Unable to reach the organization '{newOrganization}' to confirm it is the one this connection is tied to."
                : SystemChangeRefusedMessage);
        }

        if (!UpdateValuesChanged(newName, newDescription, newOrganization, newPersonalAccessToken, configurationIsValid))
            return Result.Success();

        var before = CaptureState();

        Name = newName;
        Description = newDescription;
        IsValidConfiguration = configurationIsValid;

        Configuration.Organization = newOrganization;
        Configuration.PersonalAccessToken = newPersonalAccessToken;

        RaiseChangesSince(before, actor, timestamp);

        return Result.Success();
    }

    /// <summary>
    /// Temporary method to set the system id.  The system id should not change after creation. 
    /// </summary>
    /// <remarks>This property was not originally a part of the model which is why we need a way to update it.</remarks>
    /// <param name="systemId"></param>
    /// <returns></returns>
    public Result SetSystemId(string systemId)
    {
        if (!string.IsNullOrWhiteSpace(SystemId))
        {
            return SystemId == systemId?.Trim()
                ? Result.Success()
                : Result.Failure("SystemId has already been set and cannot be changed to a different value.");
        }

        SystemId = systemId;

        return Result.Success();
    }

    public Result SyncWorkspaces(IEnumerable<AzureDevOpsBoardsWorkspace> workspaces, Instant timestamp)
    {
        Guard.Against.Null(Configuration, nameof(Configuration));
        bool hasChanges = false;

        // remove workspaces that are not in the new list
        var workspacesToRemove = Configuration.Workspaces.Where(w => !workspaces.Any(nw => nw.ExternalId == w.ExternalId)).ToList();
        foreach (var workspace in workspacesToRemove)
        {
            // TODO - what if the workspace had been configured to sync and has data?
            var result = Configuration.RemoveWorkspace(workspace);
            if (result.IsFailure)
                return result;

            // remove any teams associated with the workspace if any exist
            if (TeamConfiguration?.WorkspaceTeams.Any(t => t.WorkspaceId == workspace.ExternalId) == true)
            {
                var removeTeamsResult = TeamConfiguration.RemoveTeamsForWorkspace(workspace.ExternalId);
                if (removeTeamsResult.IsFailure)
                    return removeTeamsResult;
            }

            hasChanges = true;
        }

        // update existing or add new workspaces
        foreach (var workspace in workspaces)
        {
            var existing = Configuration.Workspaces.FirstOrDefault(w => w.ExternalId == workspace.ExternalId);
            if (existing is not null)
            {
                // compare before calling Update
                if (!string.Equals(existing.Name, workspace.Name, StringComparison.Ordinal)
                    || !string.Equals(existing.Description, workspace.Description, StringComparison.Ordinal)
                    || existing.WorkProcessId != workspace.WorkProcessId)
                {
                    var result = existing.Update(workspace.Name, workspace.Description, workspace.WorkProcessId);
                    if (result.IsFailure)
                        return result;

                    hasChanges = true;
                }
            }
            else
            {
                var result = Configuration.AddWorkspace(AzureDevOpsBoardsWorkspace.Create(
                    workspace.ExternalId,
                    workspace.Name,
                    workspace.Description,
                    workspace.WorkProcessId));

                if (result.IsFailure)
                    return result;

                hasChanges = true;
            }
        }

        if (hasChanges)
        {
            // TODO: raise a concrete "connection configuration changed" domain event here
            // once a real subscriber exists. The generic Entity*Event records were removed
            // because nothing consumed them; this gate preserves the change detection.
        }

        return Result.Success();
    }

    public Result SyncProcesses(IEnumerable<AzureDevOpsBoardsWorkProcess> processes, Instant timestamp)
    {
        Guard.Against.Null(Configuration, nameof(Configuration));
        bool hasChanges = false;

        // remove processes that are not in the new list
        var processesToRemove = Configuration.WorkProcesses.Where(w => !processes.Any(nw => nw.ExternalId == w.ExternalId)).ToList();
        foreach (var process in processesToRemove)
        {
            // TODO - what if the process had been configured to sync and has data?
            var result = Configuration.RemoveWorkProcess(process);
            if (result.IsFailure)
                return result;

            hasChanges = true;
        }

        // update existing or add new processes
        foreach (var process in processes)
        {
            var existingProcess = Configuration.WorkProcesses.FirstOrDefault(w => w.ExternalId == process.ExternalId);
            if (existingProcess is not null)
            {
                // compare before calling Update
                if (!string.Equals(existingProcess.Name, process.Name, StringComparison.Ordinal)
                    || !string.Equals(existingProcess.Description, process.Description, StringComparison.Ordinal))
                {
                    var result = existingProcess.Update(
                        process.Name,
                        process.Description);

                    if (result.IsFailure)
                        return result;

                    hasChanges = true;
                }
            }
            else
            {
                var result = Configuration.AddWorkProcess(AzureDevOpsBoardsWorkProcess.Create(
                    process.ExternalId,
                    process.Name,
                    process.Description));

                if (result.IsFailure)
                    return result;

                hasChanges = true;
            }
        }

        if (hasChanges)
        {
            // TODO: raise a concrete "connection configuration changed" domain event here
            // once a real subscriber exists. The generic Entity*Event records were removed
            // because nothing consumed them; this gate preserves the change detection.
        }

        return Result.Success();
    }

    public Result SyncTeams(List<IExternalTeam> teams, Instant timestamp)
    {
        TeamConfiguration ??= AzureDevOpsBoardsTeamConfiguration.CreateEmpty();
        bool hasChanges = false;

        var teamsToRemove = TeamConfiguration.WorkspaceTeams
            .Where(t => !teams.Any(nw => nw.Id == t.TeamId))
            .Select(t => t.TeamId)
            .ToArray();

        if (teamsToRemove.Length > 0)
        {
            var removeResult = TeamConfiguration.RemoveTeams(teamsToRemove);
            if (removeResult.IsFailure)
                return removeResult;

            hasChanges = true;
        }

        foreach (var team in teams)
        {
            var existing = TeamConfiguration.WorkspaceTeams.FirstOrDefault(t => t.TeamId == team.Id);
            if (existing is not null)
            {
                // compare before calling Upsert to avoid no-op
                if (existing.WorkspaceId != team.WorkspaceId
                    || !string.Equals(existing.TeamName, team.Name, StringComparison.Ordinal)
                    || existing.BoardId != team.BoardId)
                {
                    var result = TeamConfiguration.UpsertWorkspaceTeam(team.WorkspaceId, team.Id, team.Name, team.BoardId);
                    if (result.IsFailure)
                        return result;

                    hasChanges = true;
                }
            }
            else
            {
                var result = TeamConfiguration.UpsertWorkspaceTeam(team.WorkspaceId, team.Id, team.Name, team.BoardId);
                if (result.IsFailure)
                    return result;

                hasChanges = true;
            }
        }

        if (hasChanges)
        {
            // TODO: raise a concrete "connection configuration changed" domain event here
            // once a real subscriber exists. The generic Entity*Event records were removed
            // because nothing consumed them; this gate preserves the change detection.
        }

        return Result.Success();
    }

    public Result UpdateWorkProcessIntegrationState(IntegrationRegistration<Guid, Guid> registration, Instant timestamp)
    {
        Guard.Against.Null(Configuration, nameof(Configuration));

        var workProcess = Configuration.WorkProcesses.FirstOrDefault(wp => wp.ExternalId == registration.ExternalId);
        if (workProcess is null)
            return Result.Failure($"Unable to find work process with id {registration.ExternalId} in Azure DevOps connection with id {Id}.");

        // if already has integration, only update if the active flag changed
        if (workProcess.HasIntegration)
        {
            // If the live registration points at a different InternalId than what we hold,
            // the underlying Wayd.Work.WorkProcess was deleted and recreated. Rebind to
            // the live row rather than continuing to point at a dead id.
            if (workProcess.IntegrationState is not null
                && workProcess.IntegrationState.InternalId != registration.IntegrationState.InternalId)
            {
                var replaceResult = workProcess.ReplaceIntegrationState(registration.IntegrationState);
                if (replaceResult.IsFailure)
                    return replaceResult;
            }
            else
            {
                if (workProcess.IntegrationState is not null && workProcess.IntegrationState.IsActive == registration.IntegrationState.IsActive)
                {
                    // no change
                    return Result.Success();
                }

                var setResult = workProcess.UpdateIntegrationState(registration.IntegrationState.IsActive);
                if (setResult.IsFailure)
                    return setResult;
            }
        }
        else
        {
            var setResult = workProcess.AddIntegrationState(registration.IntegrationState);
            if (setResult.IsFailure)
                return setResult;
        }

        return Result.Success();
    }

    public Result ClearWorkProcessIntegrationState(Guid workProcessExternalId, Instant timestamp)
    {
        Guard.Against.Null(Configuration, nameof(Configuration));

        var workProcess = Configuration.WorkProcesses.FirstOrDefault(wp => wp.ExternalId == workProcessExternalId);
        if (workProcess is null)
            return Result.Failure($"Unable to find work process with id {workProcessExternalId} in Azure DevOps connection with id {Id}.");

        if (!workProcess.HasIntegration)
            return Result.Success();

        var clearResult = workProcess.RemoveIntegrationState();
        if (clearResult.IsFailure)
            return clearResult;

        return Result.Success();
    }

    public Result UpdateWorkspaceIntegrationState(IntegrationRegistration<Guid, Guid> registration, Instant timestamp)
    {
        Guard.Against.Null(Configuration, nameof(Configuration));

        var workspace = Configuration.Workspaces.FirstOrDefault(wp => wp.ExternalId == registration.ExternalId);
        if (workspace is null)
            return Result.Failure($"Unable to find workspace with id {registration.ExternalId} in Azure DevOps connection with id {Id}.");

        // if already has integration, only update if the active flag changed
        if (workspace.HasIntegration)
        {
            if (workspace.IntegrationState is not null && workspace.IntegrationState.IsActive == registration.IntegrationState.IsActive)
            {
                // no change
                return Result.Success();
            }

            var setResult = workspace.UpdateIntegrationState(registration.IntegrationState.IsActive);
            if (setResult.IsFailure)
                return setResult;
        }
        else
        {
            var setResult = workspace.AddIntegrationState(registration.IntegrationState);
            if (setResult.IsFailure)
                return setResult;
        }

        return Result.Success();
    }

    /// <summary>
    /// Takes over the Wayd workspace that earlier connections to this organization synced for one of its projects,
    /// taking it from every connection that still holds it so that no two connections ever hold one workspace. The
    /// project syncs, or stays paused, as it did on the previous holder, and syncs when no connection held it; the
    /// workspace's history watermark is on the workspace, so the next sync carries on from where the holder stopped.
    /// </summary>
    /// <param name="workspaceExternalId">The project, as this connection lists it.</param>
    /// <param name="workspaceId">The Wayd workspace already integrated for the project.</param>
    /// <param name="workspaceKey">The Wayd workspace's key, recorded so the Activity entry names it.</param>
    /// <param name="holders">
    /// Every other connection whose record names the workspace, deleted ones included, each of which gives it up.
    /// </param>
    public Result TakeOverWorkspace(Guid workspaceExternalId, Guid workspaceId, string workspaceKey, IReadOnlyCollection<AzureDevOpsBoardsConnection> holders, EventActor actor, Instant timestamp)
    {
        Guard.Against.Null(Configuration, nameof(Configuration));
        Guard.Against.NullOrWhiteSpace(workspaceKey, nameof(workspaceKey));
        Guard.Against.Null(holders, nameof(holders));

        var workspace = Configuration.Workspaces.FirstOrDefault(w => w.ExternalId == workspaceExternalId);
        if (workspace is null)
            return Result.Failure($"Unable to find workspace with id {workspaceExternalId} in Azure DevOps connection with id {Id}.");

        if (workspace.HasIntegration)
            return Result.Failure($"Project {workspace.Name} is already set up on this connection.");

        // Every holder is checked before any gives the workspace up, so a refusal changes nothing.
        List<AzureDevOpsBoardsWorkspace> held = [];
        foreach (var holder in holders)
        {
            if (holder.Id == Id)
                return Result.Failure("A connection cannot take a workspace over from itself.");

            // A project's id is unique across organizations, so a holder reaching another one is bad data.
            if (!string.IsNullOrWhiteSpace(holder.SystemId)
                && !string.Equals(holder.SystemId, SystemId, StringComparison.OrdinalIgnoreCase))
                return Result.Failure($"The connection {holder.Name} reaches another organization and cannot hand over project {workspace.Name}.");

            var holderWorkspaces = holder.Configuration.Workspaces
                .Where(w => w.IntegrationState is not null && w.IntegrationState.InternalId == workspaceId)
                .ToList();
            if (holderWorkspaces.Count == 0)
                return Result.Failure($"The connection {holder.Name} does not hold the workspace for project {workspace.Name}.");

            held.AddRange(holderWorkspaces);
        }

        // A project paused on the previous connection stays paused, so taking it over changes only who syncs it.
        var isActive = held.Count == 0 || held.Any(w => w.IntegrationIsActive);

        foreach (var heldWorkspace in held)
        {
            var removeResult = heldWorkspace.RemoveIntegrationState();
            if (removeResult.IsFailure)
                return removeResult;
        }

        var addResult = workspace.AddIntegrationState(IntegrationState<Guid>.Create(workspaceId, isActive));
        if (addResult.IsFailure)
            return addResult;

        AddDomainEvent(new ConnectionWorkspaceTakenOverEvent(Id, workspaceId, workspaceKey, workspaceExternalId, [.. holders.Select(h => h.Id).Distinct()], actor, timestamp));

        return Result.Success();
    }

    /// <summary>
    /// Turns syncing on or off for a project that has been set up. Its Wayd workspace and work
    /// items are kept either way; turning it back on resumes from where it stopped.
    /// </summary>
    public Result SetWorkspaceSync(Guid workspaceExternalId, bool isEnabled)
    {
        var workspace = Configuration.Workspaces.FirstOrDefault(w => w.ExternalId == workspaceExternalId);
        if (workspace is null)
            return Result.Failure($"Unable to find workspace with id {workspaceExternalId} in Azure DevOps connection with id {Id}.");

        if (!workspace.HasIntegration)
            return Result.Failure($"Workspace {workspace.Name} has not been set up for syncing.");

        return workspace.UpdateIntegrationState(isEnabled);
    }

    public static AzureDevOpsBoardsConnection Create(string name, string? description, string? systemId, AzureDevOpsBoardsConnectionConfiguration configuration, bool configurationIsValid, AzureDevOpsBoardsTeamConfiguration? teamConfiguration, EventActor actor, Instant timestamp)
    {
        var connector = new AzureDevOpsBoardsConnection(name, description, systemId, configuration, configurationIsValid, teamConfiguration);

        connector.RaiseCreated(actor, timestamp);

        return connector;
    }

    // Workspaces, processes and team mappings are synced from Azure DevOps, not configured here.
    protected override ConnectionSetting[] DescribeSettings() =>
        [Setting(nameof(Configuration.Organization), Configuration.Organization)];

    protected override IReadOnlyList<(string Name, string Value)> Credentials() =>
        [(nameof(Configuration.PersonalAccessToken), Configuration.PersonalAccessToken)];

    protected override IReadOnlyList<string?> CredentialScope() => [Configuration.Organization];

    /// <summary>
    /// Whether an edit to <paramref name="organization"/> may use the token it would leave in place. Checked
    /// before the edit's connection test as well as by <see cref="Update"/>, since the test sends the token.
    /// </summary>
    /// <param name="personalAccessToken">The edit's new token, or null when it keeps the stored one.</param>
    public Result CheckCredentialsFor(string organization, string? personalAccessToken) =>
        RequireCredentialsForNewScope([organization.Trim()], personalAccessToken is null, "personal access token");

    private bool UpdateValuesChanged(string name, string? description, string organization, string personalAccessToken, bool configurationIsValid)
    {
        // ordered by most likely to change
        if (!string.Equals(Name, name, StringComparison.Ordinal)) return true;
        if (!string.Equals(Description, description, StringComparison.Ordinal)) return true;
        if (!string.Equals(Configuration.PersonalAccessToken, personalAccessToken, StringComparison.Ordinal)) return true;
        if (IsValidConfiguration != configurationIsValid) return true;
        if (!string.Equals(Configuration.Organization, organization, StringComparison.Ordinal)) return true;
        return false;
    }
}
