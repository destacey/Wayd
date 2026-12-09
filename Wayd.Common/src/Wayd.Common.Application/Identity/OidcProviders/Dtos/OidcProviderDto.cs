namespace Wayd.Common.Application.Identity.OidcProviders.Dtos;

/// <summary>
/// An OIDC identity provider's full configuration, as an administrator edits it.
/// </summary>
public sealed record OidcProviderDto
{
    /// <summary>The identity provider's id.</summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Stable key of the provider, recorded on every login identity that signed in through it; cannot be changed after
    /// creation.
    /// </summary>
    public required string Name { get; set; }

    /// <summary>Label shown for the provider on the login page.</summary>
    public required string DisplayName { get; set; }

    /// <summary>Kind of provider: MicrosoftEntraId or GenericOidc. Cannot be changed after creation.</summary>
    public required string ProviderType { get; set; }

    /// <summary>The provider's HTTPS issuer base URL, used for OpenID Connect discovery.</summary>
    public required string Authority { get; set; }

    /// <summary>Public OAuth client id the provider issued for this Wayd deployment.</summary>
    public required string ClientId { get; set; }

    /// <summary>The aud claim value tokens from this provider must carry.</summary>
    public required string Audience { get; set; }

    /// <summary>OAuth scopes the client requests when signing in through this provider.</summary>
    public IReadOnlyList<string> Scopes { get; set; } = [];

    /// <summary>
    /// Tenant ids allowed to sign in, matched against the token's tid claim. Required for MicrosoftEntraId; null or
    /// ignored for GenericOidc.
    /// </summary>
    public IReadOnlyList<string>? AllowedTenantIds { get; set; }

    /// <summary>Seconds of clock difference tolerated when validating token lifetimes, from 0 to 600.</summary>
    public int ClockSkewSeconds { get; set; }

    /// <summary>
    /// Whether the provider is offered on the login page and accepts sign-ins. A disabled provider keeps its
    /// configuration and linked identities.
    /// </summary>
    public bool IsEnabled { get; set; }

    /// <summary>
    /// Whether first-time sign-ins through this provider auto-create an account.
    /// </summary>
    public bool AllowAutoRegistration { get; set; }

    /// <summary>
    /// Whether auto-registration is restricted to users with a matching employee
    /// record. Only meaningful when <c>allowAutoRegistration</c> is true.
    /// </summary>
    public bool? RequireEmployeeRecord { get; set; }

    /// <summary>
    /// Role id assigned to auto-created users. Null when auto-registration is
    /// disabled (a default role is required whenever it's enabled).
    /// </summary>
    public string? DefaultRoleId { get; set; }
}
