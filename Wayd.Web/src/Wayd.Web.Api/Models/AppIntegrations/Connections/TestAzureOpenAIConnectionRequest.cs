namespace Wayd.Web.Api.Models.AppIntegrations.Connections;

/// <summary>Azure OpenAI settings to check before saving a connection. Nothing is stored.</summary>
public sealed record TestAzureOpenAIConnectionRequest
{
    /// <summary>
    /// The Azure OpenAI resource URL.
    /// </summary>
    public string BaseUrl { get; set; } = default!;

    /// <summary>
    /// The API key for the Azure OpenAI resource.
    /// </summary>
    public string ApiKey { get; set; } = default!;

    /// <summary>
    /// The OpenAI model deployment name to test.
    /// </summary>
    public string DeploymentName { get; set; } = default!;
}
