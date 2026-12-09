using Mapster;
using Wayd.Common.Application.Dtos;

namespace Wayd.AppIntegration.Application.Connections.Dtos.AzureDevOps;

/// <summary>An Azure DevOps process discovered in a connection's organization.</summary>
public sealed record AzureDevOpsWorkProcessDto : IMapFrom<AzureDevOpsBoardsWorkProcess>
{
    /// <summary>The process's id in Azure DevOps.</summary>
    public Guid ExternalId { get; set; }

    /// <summary>The process's name in Azure DevOps.</summary>
    public required string Name { get; set; }

    /// <summary>The process's description in Azure DevOps; null when it has none.</summary>
    public string? Description { get; set; }

    /// <summary>
    /// The Wayd work process the Azure DevOps process is integrated as, and whether that integration is active;
    /// null when the process has not been integrated.
    /// </summary>
    public IntegrationStateDto? IntegrationState { get; set; }
}
