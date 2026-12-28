using Microsoft.EntityFrameworkCore;
using NodaTime;
using Wayd.Infrastructure.Persistence;

namespace Wayd.Infrastructure.Identity;

/// <summary>
/// Ends elevations when an account change takes away what they rest on, so that undoing the change does not bring
/// the access back without a new reason.
/// </summary>
internal static class AccessElevationRevocation
{
    /// <summary>
    /// Takes the lock every change to an elevation, or to the grants behind one, holds until its transaction ends.
    /// Without it an elevation could be checked against a grant that is being taken away, and be saved after the
    /// revocation looked for it. Take it before the first write, so that no two holders wait for each other's rows.
    /// </summary>
    public static Task AcquireElevationLock(this WaydDbContext db, CancellationToken cancellationToken) =>
        TransactionLock.Acquire(db.Database, "Wayd.AccessElevations", cancellationToken);

    /// <summary>Ends the elevation the user has on, if any, and saves it with the event recording it.</summary>
    public static async Task EndElevation(this WaydDbContext db, ApplicationUser user, EventActor actor, Instant now, CancellationToken cancellationToken)
    {
        var elevation = await db.AccessElevations.FirstOrDefaultAsync(e => e.UserId == user.Id && e.EndsAt > now, cancellationToken);
        if (elevation is null)
            return;

        End(elevation, user, actor, now);
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Ends each of the users' elevations that covers an area none of their roles grants any more, and saves them.
    /// Call it once the role change is saved, in the same transaction, which took the lock before that change. The whole elevation ends, including areas
    /// still granted, which the user can elevate again.
    /// </summary>
    public static async Task EndUngrantedElevations(
        this WaydDbContext db, IReadOnlyCollection<string> userIds, EventActor actor, Instant now, CancellationToken cancellationToken)
    {
        var elevations = await db.AccessElevations
            .Where(e => userIds.Contains(e.UserId) && e.EndsAt > now)
            .ToListAsync(cancellationToken);

        var anyEnded = false;
        foreach (var elevation in elevations)
        {
            // An area without a permission opens nothing, so there is nothing to take away.
            var needed = elevation.Areas.Select(ApplicationPermissions.PermissionFor).OfType<string>().ToList();
            var granted = await db.UserRoles
                .Where(ur => ur.UserId == elevation.UserId)
                .Join(db.RoleClaims, ur => ur.RoleId, rc => rc.RoleId, (_, rc) => rc)
                .Where(rc => rc.ClaimType == ApplicationClaims.Permission && needed.Contains(rc.ClaimValue!))
                .Select(rc => rc.ClaimValue!)
                .Distinct()
                .ToListAsync(cancellationToken);
            if (needed.All(granted.Contains))
                continue;

            End(elevation, await db.Users.FirstAsync(u => u.Id == elevation.UserId, cancellationToken), actor, now);
            anyEnded = true;
        }

        if (anyEnded)
            await db.SaveChangesAsync(cancellationToken);
    }

    private static void End(AccessElevation elevation, ApplicationUser user, EventActor actor, Instant now)
    {
        elevation.EndsAt = now;
        user.RecordElevationEnd([.. elevation.Areas], actor, now);
    }
}
