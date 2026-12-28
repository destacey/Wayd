using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Wayd.Infrastructure.Persistence.Activities;

namespace Wayd.Infrastructure.Persistence.Initialization;

/// <summary>
/// Takes the permissions Wayd no longer defines (<see cref="ApplicationPermissions.Retired"/>) off every role that
/// still holds one, the Admin role included.
/// </summary>
/// <remarks>
/// Each role's Activity records what it lost. The event is taken off the role before saving, because Wolverine cannot
/// route while seeders run, before the host starts; its activity entry is written here instead.
/// </remarks>
internal sealed class RetiredPermissionSeeder(ILogger<RetiredPermissionSeeder> logger) : ICustomSeeder
{
    private const int Attempts = 3;

    private readonly ILogger<RetiredPermissionSeeder> _logger = logger;

    /// <summary>
    /// Removes the retired permissions, and does nothing once no role holds one. Failing to never stops startup:
    /// a retired permission grants nothing, so the next start may remove it.
    /// </summary>
    public async Task Initialize(WaydDbContext dbContext, IDateTimeProvider dateTimeProvider, CancellationToken cancellationToken)
    {
        for (var attempt = 1; attempt <= Attempts; attempt++)
        {
            try
            {
                var names = await Remove(dbContext, dateTimeProvider, cancellationToken);
                if (names.Count > 0)
                    _logger.LogInformation("Took retired permissions off {Count} role(s): {Roles}.", names.Count, names);
                return;
            }
            catch (DbUpdateConcurrencyException)
            {
                // Another instance is starting too, or someone is editing one of the roles: read them again.
                dbContext.ChangeTracker.Clear();
            }
        }

        _logger.LogWarning("Roles kept changing, so retired permissions were not taken off them. The next start tries again.");
    }

    /// <summary>Removes them in one save, so no role loses one without the entry recording it, and names the roles.</summary>
    private static async Task<IReadOnlyList<string?>> Remove(WaydDbContext dbContext, IDateTimeProvider dateTimeProvider, CancellationToken cancellationToken)
    {
        var retired = ApplicationPermissions.Retired;
        var roles = await dbContext.Roles
            .Where(r => dbContext.RoleClaims.Any(c =>
                c.RoleId == r.Id && c.ClaimType == ApplicationClaims.Permission && retired.Contains(c.ClaimValue!)))
            .ToListAsync(cancellationToken);
        if (roles.Count == 0)
            return [];

        foreach (var role in roles)
        {
            var claims = await dbContext.RoleClaims
                .Where(c => c.RoleId == role.Id && c.ClaimType == ApplicationClaims.Permission)
                .ToListAsync(cancellationToken);
            var before = claims.Select(c => c.ClaimValue!).ToList();

            dbContext.RoleClaims.RemoveRange(claims.Where(c => retired.Contains(c.ClaimValue!)));
            role.RecordPermissionsChange(before, before.Except(retired), EventActor.System, dateTimeProvider.Now);

            var ordinal = 0;
            foreach (var domainEvent in ((IEntity)role).DomainEvents)
                dbContext.ActivityLogs.Add(ActivityLogEntryFactory.CreateActivityLogEntry(domainEvent, role, ordinal++, correlationId: null));
            role.ClearDomainEvents();
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return [.. roles.Select(r => r.Name)];
    }
}
