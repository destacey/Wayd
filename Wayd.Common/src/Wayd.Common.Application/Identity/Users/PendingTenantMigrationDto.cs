namespace Wayd.Common.Application.Identity.Users;

/// <summary>
/// A user on the provider with a staged-but-not-yet-completed tenant migration.
/// <c>sourceTenantId</c> is the user's current tenant; <c>targetTenantId</c> is the staged
/// destination they'll rebind to on their next sign-in.
/// </summary>
/// <remarks>
/// Drives the read-only "Active migrations" view.
/// </remarks>
public sealed record PendingTenantMigrationDto
{
    /// <summary>The user's id.</summary>
    public required string UserId { get; init; }

    /// <summary>The user's user name; null when none is set.</summary>
    public string? UserName { get; init; }

    /// <summary>The user's email address; null when none is set.</summary>
    public string? Email { get; init; }

    /// <summary>The tenant of the user's active sign-in identity, or null when the user has no active identity.</summary>
    /// <remarks>Read from the user's active <c>UserIdentity</c> row.</remarks>
    public string? SourceTenantId { get; init; }

    /// <summary>The Entra tenant the user is staged to move to on their next sign-in.</summary>
    public required string TargetTenantId { get; init; }

    /// <summary>When the migration was staged; null when it was staged before this time was recorded.</summary>
    public Instant? StagedAt { get; init; }

    /// <summary>
    /// When the staged link stops being honoured, from which the user's sign-in no longer completes the migration and
    /// it must be staged again. Null when it was staged before its time was recorded, which counts as expired.
    /// </summary>
    public Instant? ExpiresAt => StagedLinks.ExpiresAt(StagedAt);
}
