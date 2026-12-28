using Wayd.Common.Domain.Identity;

namespace Wayd.Web.Api.Models.UserManagement.OidcProviders;

/// <summary>Configures a new OIDC identity provider that users can sign in with.</summary>
public sealed record CreateOidcProviderRequest : IOidcRegistrationPolicyRequest
{
    /// <summary>Stable key for the provider, stored on every account that signs in through it, so it cannot be changed later. Required; at most 50 characters and unique. A Microsoft Entra ID provider must be named <c>MicrosoftEntraId</c>, no other provider may use that name, and <c>Wayd</c> is reserved.</summary>
    public required string Name { get; set; }

    /// <summary>Label shown for the provider on the sign-in page, such as Acme Okta. Required; at most 100 characters.</summary>
    public required string DisplayName { get; set; }

    /// <summary>The kind of provider: MicrosoftEntraId, which checks each sign-in's tenant against <c>allowedTenantIds</c>, or GenericOidc for any other standards-compliant provider. Cannot be changed later.</summary>
    public OidcProviderType ProviderType { get; set; }

    /// <summary>The provider's OIDC issuer URL; discovery reads <c>/.well-known/openid-configuration</c> under it. Required; an absolute HTTPS URL of at most 500 characters.</summary>
    public required string Authority { get; set; }

    /// <summary>The public OAuth client id the provider issued for this Wayd deployment. Required; at most 200 characters.</summary>
    public required string ClientId { get; set; }

    /// <summary>The <c>aud</c> claim value a token must carry, exactly as the provider issues it (for Entra v2 tokens usually the client id; for v1 tokens <c>api://</c> followed by the client id). Required; at most 500 characters.</summary>
    public required string Audience { get; set; }

    /// <summary>OAuth scopes the sign-in page requests from the provider. Not enforced when tokens are validated.</summary>
    public IReadOnlyList<string> Scopes { get; set; } = [];

    /// <summary>Entra tenant ids whose sign-ins are accepted. Required, with at least one id, for a Microsoft Entra ID provider; ignored for a generic OIDC provider.</summary>
    public IReadOnlyList<string>? AllowedTenantIds { get; set; }

    /// <summary>Tolerance, in seconds, allowed between the provider's clock and Wayd's when checking a token's lifetime; 0 to 600.</summary>
    public int ClockSkewSeconds { get; set; }

    /// <summary>Whether users can sign in through the provider. A disabled provider is hidden from the sign-in page and its tokens are refused, but its configuration and linked accounts are kept.</summary>
    public bool IsEnabled { get; set; }

    /// <summary>Whether a first sign-in by someone with no Wayd account creates one. Required: when true, <c>requireEmployeeRecord</c> and <c>defaultRoleId</c> must be set; when false, both must be omitted.</summary>
    public bool AllowAutoRegistration { get; set; }

    /// <summary>Whether auto-registration is limited to people who have a matching employee record. Required when <c>allowAutoRegistration</c> is true; must be omitted when it is false.</summary>
    public bool? RequireEmployeeRecord { get; set; }

    /// <summary>Id of the role given to accounts created by auto-registration; it cannot be a built-in role or one that grants a privileged permission or one the Admin role does not include. Required when <c>allowAutoRegistration</c> is true; must be omitted when it is false.</summary>
    public string? DefaultRoleId { get; set; }
}

/// <summary>Replaces an OIDC identity provider's settings; <c>name</c> and <c>providerType</c> cannot be changed.</summary>
public sealed record UpdateOidcProviderRequest : IOidcRegistrationPolicyRequest
{
    /// <summary>The provider's id; must match the id in the route.</summary>
    public Guid Id { get; set; }

    /// <summary>Label shown for the provider on the sign-in page, such as Acme Okta. Required; at most 100 characters.</summary>
    public required string DisplayName { get; set; }

    /// <summary>The provider's OIDC issuer URL; discovery reads <c>/.well-known/openid-configuration</c> under it. Required; an absolute HTTPS URL of at most 500 characters.</summary>
    public required string Authority { get; set; }

    /// <summary>The public OAuth client id the provider issued for this Wayd deployment. Required; at most 200 characters.</summary>
    public required string ClientId { get; set; }

    /// <summary>The <c>aud</c> claim value a token must carry, exactly as the provider issues it (for Entra v2 tokens usually the client id; for v1 tokens <c>api://</c> followed by the client id). Required; at most 500 characters.</summary>
    public required string Audience { get; set; }

    /// <summary>OAuth scopes the sign-in page requests from the provider. Not enforced when tokens are validated.</summary>
    public IReadOnlyList<string> Scopes { get; set; } = [];

    /// <summary>Entra tenant ids whose sign-ins are accepted. Required, with at least one id, for a Microsoft Entra ID provider; ignored for a generic OIDC provider.</summary>
    public IReadOnlyList<string>? AllowedTenantIds { get; set; }

    /// <summary>Tolerance, in seconds, allowed between the provider's clock and Wayd's when checking a token's lifetime; 0 to 600.</summary>
    public int ClockSkewSeconds { get; set; }

    /// <summary>Whether users can sign in through the provider. A disabled provider is hidden from the sign-in page and its tokens are refused, but its configuration and linked accounts are kept.</summary>
    public bool IsEnabled { get; set; }

    /// <summary>Whether a first sign-in by someone with no Wayd account creates one. Required: when true, <c>requireEmployeeRecord</c> and <c>defaultRoleId</c> must be set; when false, both must be omitted.</summary>
    public bool AllowAutoRegistration { get; set; }

    /// <summary>Whether auto-registration is limited to people who have a matching employee record. Required when <c>allowAutoRegistration</c> is true; must be omitted when it is false.</summary>
    public bool? RequireEmployeeRecord { get; set; }

    /// <summary>Id of the role given to accounts created by auto-registration; it cannot be a built-in role or one that grants a privileged permission or one the Admin role does not include. Required when <c>allowAutoRegistration</c> is true; must be omitted when it is false.</summary>
    public string? DefaultRoleId { get; set; }
}

public static class OidcProviderRequestMessages
{
    public const string EmployeeGateRequired =
        "RequireEmployeeRecord is required when auto-registration is enabled.";
    public const string EmployeeGateForbidden =
        "RequireEmployeeRecord must be omitted when auto-registration is disabled.";
    public const string DefaultRoleRequired =
        "A default role is required when auto-registration is enabled.";
    public const string DefaultRoleForbidden =
        "A default role must be omitted when auto-registration is disabled.";
    public const string AuthorityHttps = "Authority must be an absolute HTTPS URL.";

    public static bool BeHttpsAbsoluteUrl(string? value) =>
        !string.IsNullOrWhiteSpace(value)
        && Uri.TryCreate(value, UriKind.Absolute, out var uri)
        && string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// Structural validation for the create request. The command validator owns the checks that need services
/// (default-role existence, name uniqueness).
/// </summary>
public sealed class CreateOidcProviderRequestValidator : CustomValidator<CreateOidcProviderRequest>
{
    public CreateOidcProviderRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(50);
        RuleFor(x => x.DisplayName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Authority).NotEmpty().MaximumLength(500)
            .Must(OidcProviderRequestMessages.BeHttpsAbsoluteUrl)
            .WithMessage(OidcProviderRequestMessages.AuthorityHttps);
        RuleFor(x => x.ClientId).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Audience).NotEmpty().MaximumLength(500);
        RuleFor(x => x.ClockSkewSeconds).InclusiveBetween(0, 600);

        // Entra requires at least one allowed tenant — without it every login is
        // rejected at runtime.
        RuleFor(x => x.AllowedTenantIds)
            .Must(ids => ids != null && ids.Any(t => !string.IsNullOrWhiteSpace(t)))
            .When(x => x.ProviderType == OidcProviderType.MicrosoftEntraId)
            .WithMessage("Microsoft Entra ID providers require at least one AllowedTenantId.");

        OidcProviderRequestRules.AddRegistrationPolicyRules(this);
    }
}

/// <summary>
/// Structural validation for the update request: the create rules minus the immutable Name and ProviderType.
/// The command validator owns the service-backed checks.
/// </summary>
public sealed class UpdateOidcProviderRequestValidator : CustomValidator<UpdateOidcProviderRequest>
{
    public UpdateOidcProviderRequestValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.DisplayName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Authority).NotEmpty().MaximumLength(500)
            .Must(OidcProviderRequestMessages.BeHttpsAbsoluteUrl)
            .WithMessage(OidcProviderRequestMessages.AuthorityHttps);
        RuleFor(x => x.ClientId).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Audience).NotEmpty().MaximumLength(500);
        RuleFor(x => x.ClockSkewSeconds).InclusiveBetween(0, 600);

        OidcProviderRequestRules.AddRegistrationPolicyRules(this);
    }
}

/// <summary>
/// Registration-policy rules shared by the create and update request validators.
/// </summary>
/// <remarks>
/// Keep these as model-level <c>Must</c> rules. A property-level <c>NotNull</c>/<c>NotEmpty</c>, even behind a
/// <c>When</c>, makes the OpenAPI schema mark <c>RequireEmployeeRecord</c>/<c>DefaultRoleId</c> required and
/// non-nullable, so the generated client demands them when auto-registration is off.
/// </remarks>
internal static class OidcProviderRequestRules
{
    public static void AddRegistrationPolicyRules<T>(AbstractValidator<T> validator)
        where T : IOidcRegistrationPolicyRequest
    {
        // Disabled: reject the dependent fields here rather than let the domain refuse them later.
        validator.RuleFor(x => x)
            .Must(x => x.RequireEmployeeRecord is not null)
            .When(x => x.AllowAutoRegistration)
            .WithName(nameof(IOidcRegistrationPolicyRequest.RequireEmployeeRecord))
            .WithMessage(OidcProviderRequestMessages.EmployeeGateRequired);
        validator.RuleFor(x => x)
            .Must(x => x.RequireEmployeeRecord is null)
            .When(x => !x.AllowAutoRegistration)
            .WithName(nameof(IOidcRegistrationPolicyRequest.RequireEmployeeRecord))
            .WithMessage(OidcProviderRequestMessages.EmployeeGateForbidden);
        validator.RuleFor(x => x)
            .Must(x => !string.IsNullOrWhiteSpace(x.DefaultRoleId))
            .When(x => x.AllowAutoRegistration)
            .WithName(nameof(IOidcRegistrationPolicyRequest.DefaultRoleId))
            .WithMessage(OidcProviderRequestMessages.DefaultRoleRequired);
        validator.RuleFor(x => x)
            .Must(x => string.IsNullOrWhiteSpace(x.DefaultRoleId))
            .When(x => !x.AllowAutoRegistration)
            .WithName(nameof(IOidcRegistrationPolicyRequest.DefaultRoleId))
            .WithMessage(OidcProviderRequestMessages.DefaultRoleForbidden);
    }
}

/// <summary>
/// The flat registration-policy fields shared by the create and update requests.
/// Lets one set of cross-field rules validate both request types.
/// </summary>
internal interface IOidcRegistrationPolicyRequest
{
    bool AllowAutoRegistration { get; }
    bool? RequireEmployeeRecord { get; }
    string? DefaultRoleId { get; }
}
