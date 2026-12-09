namespace Wayd.Web.Api.Models.AppIntegrations.Connections;

/// <summary>Azure DevOps credentials to check before saving a connection; both values are required. Nothing is stored.</summary>
public class TestAzureDevOpsConnectionRequest
{
    /// <summary>The Azure DevOps organization name.</summary>
    public string Organization { get; set; } = default!;

    /// <summary>The personal access token to test against the organization.</summary>
    public string PersonalAccessToken { get; set; } = default!;
}
