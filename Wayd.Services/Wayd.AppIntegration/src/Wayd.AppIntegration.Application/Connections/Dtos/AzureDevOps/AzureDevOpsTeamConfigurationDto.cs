using Mapster;

namespace Wayd.AppIntegration.Application.Connections.Dtos.AzureDevOps;

/// <summary>
/// The Azure DevOps teams an Azure DevOps connection knows of in its projects, and the Wayd team each is mapped to.
/// </summary>
public sealed record AzureDevOpsTeamConfigurationDto : IMapFrom<AzureDevOpsBoardsTeamConfiguration>
{
    /// <summary>
    /// Teams that are associated with the workspace.
    /// </summary>
    public List<AzureDevOpsWorkspaceTeamDto> WorkspaceTeams { get; set; } = [];
}
