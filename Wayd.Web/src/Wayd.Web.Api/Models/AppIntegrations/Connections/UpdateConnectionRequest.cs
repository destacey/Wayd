using System.Text.Json.Serialization;

namespace Wayd.Web.Api.Models.AppIntegrations.Connections;

/// <summary>Updates a connection to an external system; <c>id</c> must match the id in the route. The JSON type discriminator <c>$type</c> names the connection's connector: <c>azure-devops</c>, <c>azure-openai</c>, <c>entra</c>, <c>workday</c> or <c>teams</c>.</summary>
[JsonDerivedType(typeof(UpdateAzureDevOpsConnectionRequest), typeDiscriminator: "azure-devops")]
[JsonDerivedType(typeof(UpdateAzureOpenAIConnectionRequest), typeDiscriminator: "azure-openai")]
[JsonDerivedType(typeof(UpdateEntraConnectionRequest), typeDiscriminator: "entra")]
[JsonDerivedType(typeof(UpdateWorkdayConnectionRequest), typeDiscriminator: "workday")]
[JsonDerivedType(typeof(UpdateTeamsConnectionRequest), typeDiscriminator: "teams")]
public abstract record UpdateConnectionRequest
{
    /// <summary>
    /// The unique identifier for the connection.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// The name of the connection.
    /// </summary>
    public required string Name { get; set; }

    /// <summary>
    /// The description of the connection.
    /// </summary>
    public string? Description { get; set; }
}

public class UpdateConnectionRequestValidator : CustomValidator<UpdateConnectionRequest>
{
    public UpdateConnectionRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.Id)
            .NotEmpty();

        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(128);

        RuleFor(x => x.Description)
            .MaximumLength(1024);
    }
}
