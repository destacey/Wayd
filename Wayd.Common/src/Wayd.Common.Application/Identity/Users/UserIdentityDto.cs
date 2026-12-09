namespace Wayd.Common.Application.Identity.Users;

/// <summary>
/// A sign-in identity linked to a user: the external account, by provider, tenant and subject, that signs in as this
/// user. A user has at most one active identity.
/// </summary>
public sealed record UserIdentityDto
{
    /// <summary>The identity's id.</summary>
    public Guid Id { get; set; }

    /// <summary>
    /// The login provider of the identity: Wayd for a local account, otherwise the identity provider's name.
    /// </summary>
    public string Provider { get; set; } = null!;

    /// <summary>
    /// The provider tenant the identity belongs to, such as an Entra tenant id; null when the provider has no tenants.
    /// </summary>
    public string? ProviderTenantId { get; set; }

    /// <summary>The subject (sub claim) that identifies the account at the provider.</summary>
    public string ProviderSubject { get; set; } = null!;

    /// <summary>
    /// Whether this is the identity the user currently signs in with; unlinked identities stay as history.
    /// </summary>
    public bool IsActive { get; set; }

    /// <summary>When the identity was linked to the user.</summary>
    public Instant LinkedAt { get; set; }

    /// <summary>When the identity was unlinked; null while it is active.</summary>
    public Instant? UnlinkedAt { get; set; }

    /// <summary>
    /// Why the identity was unlinked: TenantMigration, AdminRevoked, UserUnlinked or ProviderRelinked. Null while it is
    /// active.
    /// </summary>
    public string? UnlinkReason { get; set; }
}
