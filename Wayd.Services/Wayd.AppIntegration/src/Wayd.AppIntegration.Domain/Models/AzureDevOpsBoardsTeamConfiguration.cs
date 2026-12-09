using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;

namespace Wayd.AppIntegration.Domain.Models;

public sealed class AzureDevOpsBoardsTeamConfiguration
{
    [JsonConstructor]
    private AzureDevOpsBoardsTeamConfiguration() { }

    [SetsRequiredMembers]
    public AzureDevOpsBoardsTeamConfiguration(IEnumerable<AzureDevOpsBoardsWorkspaceTeam> workspaceTeams)
    {
        WorkspaceTeams = workspaceTeams?.ToList() ?? [];
    }

    /// <summary>
    /// The Azure DevOps teams of every workspace on the connection, each with its mapping to a Wayd team.
    /// </summary>
    [JsonInclude]
    public List<AzureDevOpsBoardsWorkspaceTeam> WorkspaceTeams { get; private set; } = [];

    public Result UpsertWorkspaceTeam(Guid workspaceId, Guid teamId, string teamName, Guid? boardId)
    {
        Guard.Against.Default(workspaceId, nameof(workspaceId));
        Guard.Against.Default(teamId, nameof(teamId));
        Guard.Against.NullOrWhiteSpace(teamName, nameof(teamName));
        Guard.Against.Default(boardId, nameof(boardId));

        var existingTeam = WorkspaceTeams.SingleOrDefault(w => w.WorkspaceId == workspaceId && w.TeamId == teamId);
        if (existingTeam is null)
        {
            WorkspaceTeams.Add(new AzureDevOpsBoardsWorkspaceTeam(workspaceId, teamId, teamName, boardId));
        }
        else
        {
            existingTeam.Update(teamName, boardId);
        }

        return Result.Success();
    }

    /// <summary>
    /// Removes teams from the configuration.
    /// </summary>
    /// <param name="teamIds"></param>
    /// <returns></returns>
    public Result RemoveTeams(IEnumerable<Guid> teamIds)
    {
        if (teamIds is null || !teamIds.Any())
            return Result.Success();

        WorkspaceTeams.RemoveAll(w => teamIds.Contains(w.TeamId));

        return Result.Success();
    }

    /// <summary>
    /// Clears a team's mapping to a Wayd team by replacing its entry with an unmapped copy. Setting
    /// InternalTeamId to null instead makes EF/SQL throw, because the stored procedure parameter is NULL.
    /// </summary>
    /// <param name="teamId"></param>
    /// <returns></returns>
    public Result ResetTeam(Guid teamId)
    {
        Guard.Against.Default(teamId, nameof(teamId));

        var team = WorkspaceTeams.Single(w => w.TeamId == teamId);
        WorkspaceTeams.Remove(team);

        WorkspaceTeams.Add(new AzureDevOpsBoardsWorkspaceTeam(team.WorkspaceId, team.TeamId, team.TeamName, team.BoardId));

        return Result.Success();
    }

    /// <summary>
    /// Removes teams from the configuration for a specific workspace.
    /// </summary>
    /// <param name="workspaceId"></param>
    /// <returns></returns>
    public Result RemoveTeamsForWorkspace(Guid workspaceId)
    {
        WorkspaceTeams.RemoveAll(w => w.WorkspaceId == workspaceId);

        return Result.Success();
    }

    public static AzureDevOpsBoardsTeamConfiguration CreateEmpty()
    {
        return new AzureDevOpsBoardsTeamConfiguration();
    }
}
