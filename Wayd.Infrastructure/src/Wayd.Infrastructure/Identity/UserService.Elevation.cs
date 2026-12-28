using CSharpFunctionalExtensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NodaTime;
using Wayd.Common.Application.Identity.Elevation;
using Wayd.Common.Extensions;

namespace Wayd.Infrastructure.Identity;

internal partial class UserService
{
    private const string AlreadyElevated = "Admin access is already on. Add areas to it, or end it first.";
    private const string NotElevated = "Admin access is not on, or has ended.";

    public async Task<AccessElevationDto> GetElevation(string userId, CancellationToken cancellationToken)
    {
        var available = await ElevatableAreas(userId, cancellationToken);
        var elevation = available.Count == 0
            ? null
            : await _db.AccessElevations.AsNoTracking().FirstOrDefaultAsync(e => e.UserId == userId, cancellationToken);

        return ToDto(available, elevation);
    }

    public Task<Result<AccessElevationDto>> StartElevation(string userId, StartElevationCommand command, CancellationToken cancellationToken) =>
        WhileLocked(userId, (user, ct) => Start(user, command, ct), cancellationToken);

    public Task<Result<AccessElevationDto>> AddElevationAreas(string userId, IReadOnlyCollection<ElevationArea> areas, CancellationToken cancellationToken) =>
        WhileLocked(userId, (user, ct) => AddAreas(user, areas, ct), cancellationToken);

    public Task EndElevation(string userId, CancellationToken cancellationToken) =>
        WhileLocked(userId, async (user, ct) =>
        {
            await _userIdentityStore.EndElevation(user, CurrentActor(), _dateTimeProvider.Now, ct);
            return Result.Success();
        }, cancellationToken);

    /// <summary>
    /// Runs a change to the user's elevation in a transaction holding the elevation lock, with the user as they are
    /// once it is held: a deactivation or role change it waited for has been saved by then, and one that comes after
    /// finds what this saved.
    /// </summary>
    private async Task<T> WhileLocked<T>(string userId, Func<ApplicationUser, CancellationToken, Task<T>> change, CancellationToken cancellationToken)
    {
        T result = default!;
        await _userIdentityStore.ExecuteInTransaction(async ct =>
        {
            await _userIdentityStore.AcquireElevationLock(ct);

            var user = await _db.Users.FirstAsync(u => u.Id == userId, ct);
            // The request may have loaded the user before the lock was held, and a query keeps what is tracked.
            await _db.Entry(user).ReloadAsync(ct);

            result = await change(user, ct);
        }, cancellationToken);

        return result;
    }

    private async Task<Result<AccessElevationDto>> Start(ApplicationUser user, StartElevationCommand command, CancellationToken cancellationToken)
    {
        var userId = user.Id;
        var available = await ElevatableAreas(userId, cancellationToken);
        var areas = Ordered(command.Areas);
        if (NotAllowed(areas, available) is { } refusal)
            return Result.Failure<AccessElevationDto>(refusal);

        var now = _dateTimeProvider.Now;
        var elevation = await _db.AccessElevations.FirstOrDefaultAsync(e => e.UserId == userId, cancellationToken);
        if (elevation is null)
        {
            elevation = new AccessElevation { UserId = userId };
            _db.AccessElevations.Add(elevation);
        }
        else if (ToDto(available, elevation).Active is not null)
        {
            return Result.Failure<AccessElevationDto>(AlreadyElevated);
        }

        elevation.Areas = [.. areas];
        elevation.Reason = command.Reason.Trim();
        elevation.StartedAt = now;
        elevation.EndsAt = now + Duration.FromHours((int)command.Duration);

        user.RecordElevationStart(areas, elevation.Reason, elevation.EndsAt, CurrentActor(), now);
        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("User {UserId} elevated {Areas} until {EndsAt}.", userId, areas, elevation.EndsAt);
        return ToDto(available, elevation);
    }

    private async Task<Result<AccessElevationDto>> AddAreas(ApplicationUser user, IReadOnlyCollection<ElevationArea> areas, CancellationToken cancellationToken)
    {
        var userId = user.Id;
        var available = await ElevatableAreas(userId, cancellationToken);
        var requested = Ordered(areas);
        if (NotAllowed(requested, available) is { } refusal)
            return Result.Failure<AccessElevationDto>(refusal);

        var now = _dateTimeProvider.Now;
        var elevation = await _db.AccessElevations.FirstOrDefaultAsync(e => e.UserId == userId, cancellationToken);
        if (elevation is null || !elevation.IsActiveAt(now))
            return Result.Failure<AccessElevationDto>(NotElevated);

        var added = Ordered(requested.Except(elevation.Areas));
        if (added.Length == 0)
            return ToDto(available, elevation);

        elevation.Areas = [.. Ordered(elevation.Areas.Concat(added))];

        user.RecordElevationAreasAdded(added, [.. elevation.Areas], CurrentActor(), now);
        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("User {UserId} added {Areas} to their elevation.", userId, added);
        return ToDto(available, elevation);
    }

    /// <summary>
    /// The permissions in <paramref name="granted"/> that are in effect: all but those whose area the user has not
    /// elevated.
    /// </summary>
    private async Task<List<string>> InEffect(string userId, IReadOnlyCollection<string> granted, CancellationToken cancellationToken)
    {
        // Most users hold no such permission, and this runs on every permission check.
        if (!granted.Any(p => ApplicationPermissions.ElevationAreaOf(p) is not null))
            return [.. granted];

        var now = _dateTimeProvider.Now;
        var elevation = await _db.AccessElevations.AsNoTracking().FirstOrDefaultAsync(e => e.UserId == userId, cancellationToken);
        var areas = elevation is not null && elevation.IsActiveAt(now) ? elevation.Areas : [];

        return [.. granted.Where(p => ApplicationPermissions.ElevationAreaOf(p) is not { } area || areas.Contains(area))];
    }

    private async Task<IReadOnlyList<ElevationArea>> ElevatableAreas(string userId, CancellationToken cancellationToken) =>
        Ordered((await GrantedPermissions(userId, cancellationToken))
            .Select(ApplicationPermissions.ElevationAreaOf)
            .OfType<ElevationArea>());

    private static ElevationArea[] Ordered(IEnumerable<ElevationArea> areas) => [.. areas.Distinct().Order()];

    private static string? NotAllowed(IReadOnlyCollection<ElevationArea> requested, IReadOnlyCollection<ElevationArea> available)
    {
        if (requested.Count == 0)
            return "Choose at least one area.";

        var refused = requested.Except(available).Select(a => a.GetDisplayName()).ToList();
        return refused.Count == 0 ? null : $"Your roles do not let you elevate: {string.Join(", ", refused)}.";
    }

    private AccessElevationDto ToDto(IReadOnlyList<ElevationArea> available, AccessElevation? elevation)
    {
        // An area whose permission a role change took away is elevated in name only.
        var areas = elevation is null ? [] : elevation.Areas.Where(available.Contains).ToList();

        return new AccessElevationDto
        {
            AvailableAreas = [.. available.Select(a => new ElevationAreaDto(a, a.GetDisplayName(), a.GetDisplayDescription(), ApplicationPermissions.PermissionFor(a)!))],
            Durations = [.. Enum.GetValues<ElevationDuration>().Select(d => new ElevationDurationDto(d, d.GetDisplayName()))],
            Active = elevation is not null && areas.Count > 0 && elevation.IsActiveAt(_dateTimeProvider.Now)
                ? new ActiveElevationDto(areas, elevation.Reason, elevation.StartedAt, elevation.EndsAt)
                : null,
        };
    }
}
