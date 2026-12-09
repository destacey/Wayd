using Mapster;
using Wayd.Common.Application.Dtos;

namespace Wayd.AppIntegration.Application.Connections.Dtos.AzureDevOps;

/// <summary>An Azure DevOps project discovered in a connection's organization, which can be integrated as a Wayd workspace.</summary>
public sealed record AzureDevOpsWorkspaceDto : IMapFrom<AzureDevOpsBoardsWorkspace>
{
    /// <summary>The project's id in Azure DevOps.</summary>
    public Guid ExternalId { get; set; }

    /// <summary>The project's name in Azure DevOps.</summary>
    public required string Name { get; set; }

    /// <summary>The project's description in Azure DevOps; null when it has none.</summary>
    public string? Description { get; set; }

    /// <summary>
    /// The Azure DevOps id (<c>externalId</c> of a work process) of the process the project uses; the empty GUID when
    /// it is not known.
    /// </summary>
    public Guid WorkProcessId { get; set; }

    /// <summary>
    /// The Wayd workspace the project is integrated as, and whether that integration is active; null when the
    /// project has not been integrated.
    /// </summary>
    public IntegrationStateDto? IntegrationState { get; set; }
}
