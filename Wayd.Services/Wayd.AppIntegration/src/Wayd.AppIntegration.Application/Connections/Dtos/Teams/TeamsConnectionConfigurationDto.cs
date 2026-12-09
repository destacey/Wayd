using Wayd.AppIntegration.Domain.Models.Teams;

namespace Wayd.AppIntegration.Application.Connections.Dtos.Teams;

/// <summary>
/// A Microsoft Teams connection's Microsoft Graph app-registration credentials; the <c>configuration</c> of a
/// Teams connection's details.
/// </summary>
public sealed record TeamsConnectionConfigurationDto : IMapFrom<TeamsConnectionConfiguration>
{
    /// <summary>The Entra ID (Azure AD) tenant identifier.</summary>
    public required string TenantId { get; set; }

    /// <summary>The application (client) identifier for the app registration used to call Microsoft Graph.</summary>
    public required string ClientId { get; set; }

    /// <summary>The client secret for the app registration. Returned masked as a fixed-width placeholder.</summary>
    public required string ClientSecret { get; set; }

    public void MaskClientSecret()
        => ClientSecret = ConnectionSecret.Masked(ClientSecret);
}
