using Wayd.AppIntegration.Application.Connections.Commands.Teams;

namespace Wayd.Web.Api.Models.AppIntegrations.Connections;

/// <summary>Creates a Microsoft Teams connection, which holds the Microsoft Graph credentials used to create chats and calendar events and syncs no data; send it with the type discriminator <c>teams</c>. Saving does not test the credentials.</summary>
public sealed record CreateTeamsConnectionRequest : CreateConnectionRequest
{
    /// <summary>The Microsoft Entra tenant id of the organization's Microsoft Teams. Required; at most 64 characters.</summary>
    public required string TenantId { get; set; }

    /// <summary>The application (client) id of the Entra app registration used to call Microsoft Graph. Required; at most 64 characters.</summary>
    public required string ClientId { get; set; }

    /// <summary>The client secret of the Entra app registration. Required; at most 512 characters. Returned only in masked form.</summary>
    public required string ClientSecret { get; set; }

    public CreateTeamsConnectionCommand ToCommand()
        => new(Name, Description, TenantId, ClientId, ClientSecret);
}

public sealed class CreateTeamsConnectionRequestValidator : CustomValidator<CreateTeamsConnectionRequest>
{
    public CreateTeamsConnectionRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        Include(new CreateConnectionRequestValidator());

        RuleFor(x => x.TenantId).NotEmpty().MaximumLength(64);
        RuleFor(x => x.ClientId).NotEmpty().MaximumLength(64);
        RuleFor(x => x.ClientSecret).NotEmpty().MaximumLength(512);
    }
}
