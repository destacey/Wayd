using Wayd.Common.Extensions;

namespace Wayd.Web.Api.Models.AppIntegrations.Connections;

/// <summary>Sets up an Azure DevOps project on a connection for syncing by creating its Wayd workspace; <c>id</c> must match the connection id in the route.</summary>
public sealed record InitWorkspaceIntegrationRequest
{
    /// <summary>
    /// The unique identifier of the connection.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// The workspace's identifier in the external system.
    /// </summary>
    public Guid ExternalId { get; set; }

    /// <summary>
    /// The key for the new Wayd workspace: 2 to 20 uppercase letters and digits, starting with a letter.
    /// </summary>
    public string WorkspaceKey { get; set; } = default!;

    /// <summary>
    /// The name for the new Wayd workspace.
    /// </summary>
    public string WorkspaceName { get; set; } = default!;}

public sealed class InitWorkspaceIntegrationRequestValidator : CustomValidator<InitWorkspaceIntegrationRequest>
{
    public InitWorkspaceIntegrationRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(t => t.Id)
            .NotEmpty();

        RuleFor(t => t.ExternalId)
            .NotEmpty();

        RuleFor(t => t.WorkspaceKey)
            .NotEmpty()
            .MinimumLength(2)
            .MaximumLength(20)
            .Must(t => t.IsValidWorkspaceKeyFormat())
                .WithMessage("Invalid workspace key format. Workspace key's must be uppercase letters and numbers only and start with an uppercase letter.");

        RuleFor(c => c.WorkspaceName)
            .NotEmpty()
            .MaximumLength(64);    }
}
