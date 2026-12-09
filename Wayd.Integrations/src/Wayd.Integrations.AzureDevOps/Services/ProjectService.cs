using System.Net;
using CSharpFunctionalExtensions;
using Microsoft.Extensions.Logging;
using Wayd.Common.Application.Interfaces.ExternalWork;
using Wayd.Common.Application.Logging;
using Wayd.Common.Extensions;
using Wayd.Integrations.AzureDevOps.Clients;
using Wayd.Integrations.AzureDevOps.Extensions;
using Wayd.Integrations.AzureDevOps.Models;
using Wayd.Integrations.AzureDevOps.Models.Projects;

namespace Wayd.Integrations.AzureDevOps.Services;

internal sealed class ProjectService(HttpClient httpClient, string organizationUrl, string token, string apiVersion, ILogger<ProjectService> logger)
{
    private readonly ProjectClient _projectClient = new(httpClient, organizationUrl, token, apiVersion);
    private readonly ILogger<ProjectService> _logger = logger;
    private readonly int _maxBatchSize = 100;

    // Deliberately small: enough to collapse the per-team settings N+1 without bursting against
    // Azure DevOps throttling or competing with interactive traffic on the API host.
    private readonly int _teamSettingsMaxConcurrency = 4;

    /// <summary>
    /// Every project in the organization, read in batches of 100.
    /// </summary>
    /// <param name="cancellationToken">Cancels the requests.</param>
    /// <returns>The projects, or a failure carrying the error text of the first failed batch.</returns>
    public async Task<Result<List<ProjectDto>>> GetProjects(CancellationToken cancellationToken)
    {
        List<ProjectDto> projects = [];

        while (true)
        {
            var batch = await _projectClient.GetProjects(top: _maxBatchSize, skip: projects.Count, cancellationToken).ConfigureAwait(false);
            if (!batch.IsSuccessful)
            {
                _logger.LogError("Error getting projects from Azure DevOps: {ErrorMessage}.", batch.GetErrorText());
                return Result.Failure<List<ProjectDto>>(batch.GetErrorText());
            }

            if (batch.Data is null)
                break;

            projects.AddRange(batch.Data.Items);

            if (batch.Data.Count < _maxBatchSize)
                break;
        }

        if (_logger.IsEnabled(LogLevel.Debug))
            _logger.LogDebug("{ProjectCount} projects found ", projects.Count);

        return projects;
    }

    /// <summary>
    /// A project's details and properties from Azure DevOps.
    /// </summary>
    /// <param name="projectIdOrName">The project's id or name.</param>
    /// <param name="cancellationToken">Cancels the requests.</param>
    /// <returns>The project, or a failure when either request fails or returns nothing.</returns>
    public async Task<Result<ProjectDetailsDto>> GetProject(string projectIdOrName, CancellationToken cancellationToken)
    {
        var projectResponse = await _projectClient.GetProject(projectIdOrName, cancellationToken).ConfigureAwait(false);
        if (!projectResponse.IsSuccessful && projectResponse.StatusCode != HttpStatusCode.NotFound)
        {
            var statusDescription = projectResponse.StatusCode is 0 ? "Connection Error" : projectResponse.StatusDescription;
            var errorMessage = projectResponse.ErrorMessage is null ? statusDescription : $"{statusDescription} - {projectResponse.ErrorMessage}";
            _logger.LogError("Error getting project {ProjectIdOrName} from Azure DevOps: {ErrorMessage}.", projectIdOrName, errorMessage);
            return Result.Failure<ProjectDetailsDto>(errorMessage);
        }
        else if ((!projectResponse.IsSuccessful && projectResponse.StatusCode is HttpStatusCode.NotFound) || projectResponse.Data is null)
        {
            var errorMesssage = projectResponse.IsSuccessful ? "No project data returned" : projectResponse.StatusDescription;
            _logger.LogError("Error getting project {ProjectIdOrName} from Azure DevOps: {ErrorMessage}.", projectIdOrName, errorMesssage);
            return Result.Failure<ProjectDetailsDto>(errorMesssage);
        }

        var propertiesResponse = await _projectClient.GetProjectProperties(projectResponse.Data.Id, cancellationToken).ConfigureAwait(false);
        if (!propertiesResponse.IsSuccessful && propertiesResponse.StatusCode != HttpStatusCode.NotFound)
        {
            var statusDescription = propertiesResponse.StatusCode is 0 ? "Connection Error" : propertiesResponse.StatusDescription;
            var errorMessage = propertiesResponse.ErrorMessage is null ? statusDescription : $"{statusDescription} - {propertiesResponse.ErrorMessage}";
            _logger.LogError("Error getting project properties {ProjectId} from Azure DevOps: {ErrorMessage}.", projectIdOrName, errorMessage);
            return Result.Failure<ProjectDetailsDto>(errorMessage);
        }
        else if ((!propertiesResponse.IsSuccessful && propertiesResponse.StatusCode is HttpStatusCode.NotFound) || propertiesResponse.Data is null)
        {
            var errorMesssage = propertiesResponse.IsSuccessful ? "No project properties data returned" : propertiesResponse.StatusDescription;
            _logger.LogError("Error getting project properties {ProjectId} from Azure DevOps: {ErrorMessage}.", projectIdOrName, errorMesssage);
            return Result.Failure<ProjectDetailsDto>(errorMesssage);
        }

        return ProjectDetailsDto.Create(projectResponse.Data, [.. propertiesResponse.Data.Value]);
    }

    /// <summary>
    /// The teams of each of <paramref name="projectIds"/>, with each team's backlog iteration from its settings. Fails
    /// when no ids are given, a team request fails, or a project has no teams; a team whose settings
    /// cannot be read is left out.
    /// </summary>
    public async Task<Result<List<IExternalTeam>>> GetTeams(Guid[] projectIds, CancellationToken cancellationToken)
    {
        List<IExternalTeam> teams = [];

        if (projectIds is null || projectIds.Length == 0)
        {
            string message = "No project ids provided to get teams from Azure DevOps.";
            _logger.LogWarning(message);
            return Result.Failure<List<IExternalTeam>>(message);
        }

        foreach (var id in projectIds)
        {
            // The teams endpoint caps results (default 100), so page like GetProjects does.
            List<TeamDto> projectTeams = [];
            while (true)
            {
                var response = await _projectClient.GetProjectTeams(id, top: _maxBatchSize, skip: projectTeams.Count, cancellationToken).ConfigureAwait(false);
                if (!response.IsSuccessful)
                {
                    _logger.LogError("Error getting teams for project {ProjectId} from Azure DevOps: {ErrorMessage}.", id, response.GetErrorText());
                    return Result.Failure<List<IExternalTeam>>($"Error getting teams for project {id} from Azure DevOps"); // each project should have at least one team
                }

                if (response.Data is null)
                    break;

                projectTeams.AddRange(response.Data.Value);

                if (response.Data.Value.Count < _maxBatchSize)
                    break;
            }

            if (projectTeams.Count == 0)
            {
                if (_logger.IsEnabled(LogLevel.Debug))
                    _logger.LogDebug("No teams found for project {ProjectId}.", id);
                return Result.Failure<List<IExternalTeam>>($"Error getting teams for project {id} from Azure DevOps"); // each project should have at least one team
            }

            // Team settings (backlog iteration → boardId) are fetched with bounded concurrency. Results
            // land in a slot per team to keep the output order deterministic; a failed settings lookup
            // skips just that team.
            var teamSlots = new IExternalTeam?[projectTeams.Count];
            var parallelOptions = new ParallelOptions
            {
                MaxDegreeOfParallelism = _teamSettingsMaxConcurrency,
                CancellationToken = cancellationToken
            };

            await Parallel.ForEachAsync(Enumerable.Range(0, projectTeams.Count), parallelOptions, async (index, ct) =>
            {
                var team = projectTeams[index];
                var teamSettingsResponse = await _projectClient.GetProjectTeamsSettings(id, team.Id, ct).ConfigureAwait(false);
                if (!teamSettingsResponse.IsSuccessful)
                {
                    _logger.LogError("Error getting team settings for team {TeamId} in project {ProjectId} from Azure DevOps: {ErrorMessage}.", team.Id, id, teamSettingsResponse.GetErrorText());
                    return;
                }
                if (teamSettingsResponse.Data is null)
                {
                    _logger.LogWarning("No team settings found for team {TeamId} in project {ProjectId}.", team.Id, id);
                    return;
                }

                teamSlots[index] = team.ToAzdoTeam(id, teamSettingsResponse.Data.BacklogIteration?.Id);
            }).ConfigureAwait(false);

            foreach (var team in teamSlots)
            {
                if (team is not null)
                    teams.Add(team);
            }

            if (_logger.IsEnabled(LogLevel.Debug))
                _logger.LogDebug("{TeamCount} teams found for project {ProjectId}.", projectTeams.Count, id);
        }

        return teams;
    }

    /// <summary>
    /// The project's area paths, flattened.
    /// </summary>
    /// <param name="projectName">The Azure DevOps project name.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The area nodes, or a failure when the request fails or returns no tree.</returns>
    public async Task<Result<List<ClassificationNodeResponse>>> GetAreaPaths(string projectName, CancellationToken cancellationToken)
    {
        var response = await _projectClient.GetAreaPaths(projectName, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessful)
        {
            _logger.LogError("Error getting areas for project {ProjectId} from Azure DevOps: {ErrorMessage}.", projectName, response.GetErrorText());
            return Result.Failure<List<ClassificationNodeResponse>>(response.GetErrorText());
        }
        if (response.Data is null)
        {
            _logger.LogWarning("No areas found for project {ProjectId}.", projectName);
            return Result.Failure<List<ClassificationNodeResponse>>($"No areas found for project {projectName}");
        }

        var areaPaths = response.Data.FlattenHierarchy(a => a.Children).ToList();

        if (_logger.IsEnabled(LogLevel.Debug))
            _logger.LogDebug("{AreaCount} areas found for project {ProjectId}.", areaPaths.Count, projectName);

        return areaPaths;
    }

    /// <summary>
    /// The project's iterations, flattened. With <paramref name="teamSettings"/>, each iteration is assigned
    /// the team whose backlog iteration it is or sits under.
    /// </summary>
    /// <param name="projectName">The Azure DevOps project name.</param>
    /// <param name="teamSettings">Backlog iteration id by team id; a team with no backlog iteration is skipped.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The iterations, or a failure when the request fails or returns no tree.</returns>
    public async Task<Result<List<IterationDto>>> GetIterations(string projectName, Dictionary<Guid, Guid?>? teamSettings, CancellationToken cancellationToken)
    {
        var response = await _projectClient.GetIterationPaths(projectName, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessful)
        {
            _logger.LogError("Error getting iterations for project {ProjectId} from Azure DevOps: {ErrorMessage}.", projectName, response.GetErrorText());
            return Result.Failure<List<IterationDto>>(response.GetErrorText());
        }
        if (response.Data is null)
        {
            _logger.LogWarning("No iterations found for project {ProjectId}.", projectName);
            return Result.Failure<List<IterationDto>>($"No iterations found for project {projectName}");
        }

        Dictionary<Guid, Guid> iterationTeamMapping = ConvertTeamSettingsToIterationTeamMapping(teamSettings);

        var iterations = FlattenAndSetTeamIds(response.Data, iterationTeamMapping).ToList();

        if (_logger.IsEnabled(LogLevel.Debug))
            _logger.LogDebug("{IterationCount} iterations found for project {ProjectId}.", iterations.Count, projectName);

        return iterations;
    }

    /// <summary>
    /// Flattens the iteration tree in one pass, giving each iteration its mapped team or, failing that, its
    /// parent's.
    /// </summary>
    /// <param name="root">The root iteration node from Azure DevOps.</param>
    /// <param name="iterationTeamMapping">Team id by iteration id.</param>
    private static IEnumerable<IterationDto> FlattenAndSetTeamIds(
        IterationNodeResponse root,
        Dictionary<Guid, Guid> iterationTeamMapping)
    {
        Stack<(IterationNodeResponse Node, Guid? ParentTeamId)> stack = new();
        stack.Push((root, null));

        while (stack.Count > 0)
        {
            var (current, parentTeamId) = stack.Pop();

            // An iteration without its own team mapping inherits its parent's team.
            var teamId = iterationTeamMapping.TryGetValue(current.Identifier, out var mappedTeamId)
                ? mappedTeamId
                : parentTeamId;

            yield return IterationDto.FromIterationNodeResponse(current, teamId);

            if (current.Children is not null)
            {
                foreach (var child in current.Children)
                {
                    stack.Push((child, teamId));
                }
            }
        }
    }

    private Dictionary<Guid, Guid> ConvertTeamSettingsToIterationTeamMapping(Dictionary<Guid, Guid?>? teamSettings)
    {
        if (teamSettings is null || teamSettings.Count == 0)
            return [];

        var iterationTeamMapping = new Dictionary<Guid, Guid>(teamSettings.Count);

        foreach (var kv in teamSettings)
        {
            var teamId = kv.Key;
            var iterationId = kv.Value;

            if (iterationId is null)
                continue;

            if (!iterationTeamMapping.TryAdd(iterationId.Value, teamId))
            {
                _iterationAlreadyMapped(_logger, iterationId.Value, teamId, null);
            }
        }

        return iterationTeamMapping;
    }

    private static readonly Action<ILogger, Guid, Guid, Exception?> _iterationAlreadyMapped =
        LoggerMessage.Define<Guid, Guid>(LogLevel.Warning, AppEventId.Integrations_AzureDevOps_ProjectService_DuplicateIterationTeamMapping.ToEventId(),
            "Iteration {IterationId} is already mapped to team {TeamId}.");
}
