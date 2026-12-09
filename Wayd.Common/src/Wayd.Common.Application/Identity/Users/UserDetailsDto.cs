using Wayd.Common.Application.Dtos;
using Wayd.Common.Application.Identity.Roles;

namespace Wayd.Common.Application.Identity.Users;

/// <summary>
/// A user account's details: profile, sign-in provider, staged migrations, linked employee and roles. Returned by the
/// user endpoints.
/// </summary>
public sealed record UserDetailsDto
{
    /// <summary>The user's id.</summary>
    public string Id { get; set; } = null!;

    /// <summary>The user's user name, used to sign in to a local account.</summary>
    public string? UserName { get; set; }

    /// <summary>The user's first name.</summary>
    public string? FirstName { get; set; }

    /// <summary>The user's last name.</summary>
    public string? LastName { get; set; }

    /// <summary>The user's email address.</summary>
    public string? Email { get; set; }

    /// <summary>Whether the account is active; an inactive user cannot sign in.</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>When the account's lockout ends; null or a past instant when the account is not locked out.</summary>
    public Instant? LockoutEnd { get; set; }

    /// <summary>The user's phone number; null when none is recorded.</summary>
    public string? PhoneNumber { get; set; }

    /// <summary>
    /// How the user signs in: Wayd for a local account, otherwise the name of the identity provider they sign in
    /// through.
    /// </summary>
    public string LoginProvider { get; set; } = null!;

    /// <summary>The Entra tenant the user's next sign-in is staged to move them to, or their first sign-in is staged from.</summary>
    public string? PendingMigrationTenantId { get; set; }

    /// <summary>When the tenant link was staged.</summary>
    public Instant? PendingMigrationTenantStagedAt { get; set; }

    /// <summary>
    /// When the staged tenant link stops being honoured and must be staged again. Null when none is staged, or when it
    /// was staged before its time was recorded, which counts as expired.
    /// </summary>
    public Instant? PendingMigrationTenantExpiresAt => PendingMigrationTenantId is null ? null : StagedLinks.ExpiresAt(PendingMigrationTenantStagedAt);

    /// <summary>The name of the identity provider the user is staged to move to; their next sign-in through it completes the move.</summary>
    public string? PendingMigrationProviderId { get; set; }

    /// <summary>When the provider move was staged.</summary>
    public Instant? PendingMigrationProviderStagedAt { get; set; }

    /// <summary>
    /// When the staged provider move stops being honoured and must be staged again. Null when none is staged, or when
    /// it was staged before its time was recorded, which counts as expired.
    /// </summary>
    public Instant? PendingMigrationProviderExpiresAt => PendingMigrationProviderId is null ? null : StagedLinks.ExpiresAt(PendingMigrationProviderStagedAt);

    /// <summary>
    /// Whether the user has an identity they can sign in with. False for an admin-created
    /// Entra user who has not yet signed in.
    /// </summary>
    public bool HasActiveIdentity { get; set; }

    /// <summary>
    /// When the user was last seen making a request, recorded at most every 30 minutes; null if never seen.
    /// </summary>
    public Instant? LastActivityAt { get; set; }

    /// <summary>The employee record linked to the user; null when none is linked.</summary>
    public NavigationDto? Employee { get; set; }

    /// <summary>The roles assigned to the user.</summary>
    public List<RoleListDto> Roles { get; set; } = [];
}

