using Wayd.AppIntegration.Application.Connections.Commands.AzureOpenAI;

namespace Wayd.Web.Api.Models.AppIntegrations.Connections;

/// <summary>Updates an Azure OpenAI connection; send it with the type discriminator <c>azure-openai</c>.</summary>
public sealed record UpdateAzureOpenAIConnectionRequest : UpdateConnectionRequest
{
    /// <summary>
    /// The Azure OpenAI resource URL: absolute HTTPS, with no credentials in it.
    /// </summary>
    public required string BaseUrl { get; set; }

    /// <summary>
    /// The API key for the Azure OpenAI resource. Leave blank to keep the stored value, unless the update changes
    /// the Base URL's host or port, which needs it entered again.
    /// </summary>
    /// <remarks>
    /// A stored credential is only sent where it was entered for. There is no way to clear it: the connection
    /// cannot function without a credential, so removal means deleting the connection.
    /// </remarks>
    public string? ApiKey { get; set; }

    /// <summary>
    /// The OpenAI model deployment name to use for this connection (e.g. "gpt-4o").
    /// </summary>
    public required string DeploymentName { get; set; }

    public UpdateAzureOpenAIConnectionCommand ToCommand()
        => new(Id, Name, BaseUrl, Description, DeploymentName, ApiKey);
}

public sealed class UpdateAzureOpenAIConnectionRequestValidator : CustomValidator<UpdateAzureOpenAIConnectionRequest>
{
    public UpdateAzureOpenAIConnectionRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        Include(new UpdateConnectionRequestValidator());

        RuleFor(x => x.BaseUrl)
            .NotEmpty()
            .MaximumLength(256);

        RuleFor(x => x.ApiKey)
            .MaximumLength(256);

        RuleFor(x => x.DeploymentName)
            .NotEmpty()
            .MaximumLength(128);
    }
}
