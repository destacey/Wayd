namespace Wayd.Common.Application.Identity.Users;

/// <summary>
/// A user eligible to be bulk-migrated off a given source tenant: bound to the
/// provider via an active identity on that tenant, with no migration already pending.
/// </summary>
public sealed record TenantMigrationCandidateDto
{
    /// <summary>The user's id.</summary>
    public required string UserId { get; init; }

    /// <summary>The user's user name; null when none is set.</summary>
    public string? UserName { get; init; }

    /// <summary>The user's email address; null when none is set.</summary>
    public string? Email { get; init; }

    /// <summary>The user's first name; null when none is set.</summary>
    public string? FirstName { get; init; }

    /// <summary>The user's last name; null when none is set.</summary>
    public string? LastName { get; init; }

    /// <summary>Whether the user account is active.</summary>
    public bool IsActive { get; init; }
}
