using System.Text.Json.Serialization;

namespace Wayd.Web.Api.Models.AppIntegrations.Connections;

/// <summary>Creates a connection to an external system. The JSON type discriminator <c>$type</c> names the connector: <c>azure-devops</c>, <c>azure-openai</c>, <c>entra</c>, <c>workday</c> or <c>teams</c>, and the connector's own fields follow.</summary>
[JsonDerivedType(typeof(CreateAzureDevOpsConnectionRequest), typeDiscriminator: "azure-devops")]
[JsonDerivedType(typeof(CreateAzureOpenAIConnectionRequest), typeDiscriminator: "azure-openai")]
[JsonDerivedType(typeof(CreateEntraConnectionRequest), typeDiscriminator: "entra")]
[JsonDerivedType(typeof(CreateWorkdayConnectionRequest), typeDiscriminator: "workday")]
[JsonDerivedType(typeof(CreateTeamsConnectionRequest), typeDiscriminator: "teams")]
public abstract record CreateConnectionRequest
{
    /// <summary>
    /// The name of the connection.
    /// </summary>
    public required string Name { get; set; }

    /// <summary>
    /// The description of the connection.
    /// </summary>
    public string? Description { get; set; }
}

public class CreateConnectionRequestValidator : CustomValidator<CreateConnectionRequest>
{
    public CreateConnectionRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(128);

        RuleFor(x => x.Description)
            .MaximumLength(1024);
    }
}
