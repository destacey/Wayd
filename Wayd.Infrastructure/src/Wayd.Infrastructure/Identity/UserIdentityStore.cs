using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NodaTime;
using Wayd.Infrastructure.Auth.Bootstrap;
using Wayd.Infrastructure.Persistence.Extensions;

namespace Wayd.Infrastructure.Identity;

internal sealed class UserIdentityStore(WaydDbContext db, ILogger<UserIdentityStore> logger) : IUserIdentityStore
{
    private readonly WaydDbContext _db = db;
    private readonly ILogger<UserIdentityStore> _logger = logger;

    public Task<UserIdentity?> FindActive(string provider, string? tenantId, string subject, CancellationToken cancellationToken = default)
    {
        return _db.UserIdentities
            .Include(ui => ui.User)
            .FirstOrDefaultAsync(ui =>
                ui.IsActive &&
                ui.Provider == provider &&
                ui.ProviderTenantId == tenantId &&
                ui.ProviderSubject == subject,
                cancellationToken);
    }

    public async Task<IReadOnlyList<UserIdentity>> FindActiveByNullTenant(string provider, string subject, CancellationToken cancellationToken = default)
    {
        return await _db.UserIdentities
            .Include(ui => ui.User)
            .Where(ui =>
                ui.IsActive &&
                ui.Provider == provider &&
                ui.ProviderTenantId == null &&
                ui.ProviderSubject == subject)
            .Take(2)
            .ToListAsync(cancellationToken);
    }

    public Task<bool> ExistsActive(string userId, string provider, CancellationToken cancellationToken = default)
    {
        return _db.UserIdentities.AnyAsync(ui =>
            ui.UserId == userId &&
            ui.IsActive &&
            ui.Provider == provider,
            cancellationToken);
    }

    public async Task<IReadOnlyCollection<string>> GetActiveUserIdsOnTenant(
        string provider, string tenantId, IReadOnlyCollection<string> userIds, CancellationToken cancellationToken = default)
    {
        if (userIds.Count == 0)
            return [];

        return await _db.UserIdentities
            .Where(ui =>
                ui.IsActive &&
                ui.Provider == provider &&
                ui.ProviderTenantId == tenantId &&
                userIds.Contains(ui.UserId))
            .Select(ui => ui.UserId)
            .ToListAsync(cancellationToken);
    }

    public Task<int> CountActiveByProvider(string provider, CancellationToken cancellationToken = default)
    {
        return _db.UserIdentities.CountAsync(ui =>
            ui.IsActive &&
            ui.Provider == provider,
            cancellationToken);
    }

    public async Task<IReadOnlyDictionary<string, string>> GetActiveSubjectsByProvider(string provider, CancellationToken cancellationToken = default)
    {
        // The "at most one active identity per user+provider" invariant is
        // enforced in application code, not at the schema level — so defensively
        // group here rather than letting ToDictionaryAsync throw if a bad row
        // slips through. Duplicates are logged and the latest-linked row wins,
        // so a batch sync can complete on otherwise-healthy users.
        var rows = await _db.UserIdentities
            .Where(ui => ui.IsActive && ui.Provider == provider)
            .Select(ui => new { ui.UserId, ui.ProviderSubject, ui.LinkedAt })
            .ToListAsync(cancellationToken);

        var result = new Dictionary<string, string>(rows.Count);
        foreach (var group in rows.GroupBy(r => r.UserId))
        {
            if (group.Count() > 1)
            {
                _logger.LogWarning(
                    "UserIdentity invariant violation: user {UserId} has {Count} active identities for provider {Provider}. Using most recently linked row.",
                    group.Key, group.Count(), provider);
            }

            var winner = group.OrderByDescending(r => r.LinkedAt).First();
            result[group.Key] = winner.ProviderSubject;
        }

        return result;
    }

    public async Task<int> DeactivateAllActive(string userId, Instant unlinkedAt, string unlinkReason, CancellationToken cancellationToken = default)
    {
        var active = await _db.UserIdentities
            .Where(ui => ui.UserId == userId && ui.IsActive)
            .ToListAsync(cancellationToken);

        foreach (var row in active)
        {
            row.IsActive = false;
            row.UnlinkedAt = unlinkedAt;
            row.UnlinkReason = unlinkReason;
        }

        if (active.Count > 0)
        {
            await _db.SaveChangesAsync(cancellationToken);
        }

        return active.Count;
    }

    public async Task<bool> TryPopulateTenant(Guid identityId, string tenantId, CancellationToken cancellationToken = default)
    {
        // Conditional UPDATE: only succeeds if the row still has a NULL tenant.
        // Two concurrent logins could both see the backfilled NULL-tenant row; the
        // one whose UPDATE lands first wins, the other gets 0 rows affected and must
        // re-resolve (their tenantId might match the now-populated row, or might not).
        var rowsAffected = await _db.UserIdentities
            .Where(ui => ui.Id == identityId && ui.ProviderTenantId == null)
            .ExecuteUpdateAsync(
                updates => updates.SetProperty(ui => ui.ProviderTenantId, tenantId),
                cancellationToken);

        return rowsAffected == 1;
    }

    public async Task Add(UserIdentity identity, CancellationToken cancellationToken = default)
    {
        _db.UserIdentities.Add(identity);
        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            // A concurrent caller inserted the same (provider, tenant, subject) row
            // between our caller's ExistsActive check and this insert. The logical
            // outcome ("a row exists") is achieved, so we swallow and detach the
            // rejected entity so the context stays usable.
            _db.Entry(identity).State = EntityState.Detached;
        }
    }

    public async Task Update(UserIdentity identity, CancellationToken cancellationToken = default)
    {
        _db.UserIdentities.Update(identity);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task ExecuteInTransaction(Func<CancellationToken, Task> action, CancellationToken cancellationToken = default)
    {
        if (_db.Database.CurrentTransaction is not null)
        {
            await action(cancellationToken);
            return;
        }

        await using var unitOfWork = await _db.BeginUnitOfWork(cancellationToken);

        await action(cancellationToken);

        await unitOfWork.CommitAsync(cancellationToken);
    }

    public Task AcquireElevationLock(CancellationToken cancellationToken = default) =>
        _db.AcquireElevationLock(cancellationToken);

    public Task EndElevation(ApplicationUser user, EventActor actor, Instant now, CancellationToken cancellationToken = default) =>
        _db.EndElevation(user, actor, now, cancellationToken);

    public Task EndUngrantedElevation(ApplicationUser user, EventActor actor, Instant now, CancellationToken cancellationToken = default) =>
        _db.EndUngrantedElevations([user.Id], actor, now, cancellationToken);

    public Task AcquireFirstRunSetupLock(CancellationToken cancellationToken = default) =>
        FirstRunSetupLock.Acquire(_db.Database, cancellationToken);
}
