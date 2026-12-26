using CSharpFunctionalExtensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Wayd.Infrastructure.Persistence.Extensions;
using NodaTime;
using Wayd.Common.Application.Identity.Elevation;
using Wayd.Common.Extensions;

namespace Wayd.Infrastructure.Identity;

internal partial class UserService
{
    private const string AlreadyElevated = "Admin access is already on. Add areas to it, or end it first.";
    private const string NotElevated = "Admin access is not on, or has ended.";
    private const string ElevationChanged = "Admin access was changed in another browser. Try again.";

    public async Task<AccessElevationDto> GetElevation(string userId, CancellationToken cancellationToken)
    {
        var available = await ElevatableAreas(userId, cancellationToken);
        var elevation = available.Count == 0
            ? null
            : await _db.AccessElevations.AsNoTracking().FirstOrDefaultAsync(e => e.UserId == userId, cancellationToken);

        return ToDto(available, elevation);
    }

    public async Task<Result<AccessElevationDto>> StartElevation(string userId, StartElevationCommand command, CancellationToken cancellationToken)
    {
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

        var user = await _db.Users.FirstAsync(u => u.Id == userId, cancellationToken);
        user.RecordElevationStart(areas, elevation.Reason, elevation.EndsAt, CurrentActor(), now);

        if (!await SaveElevation(user, cancellationToken))
            return Result.Failure<AccessElevationDto>(ElevationChanged);

        _logger.LogInformation("User {UserId} elevated {Areas} until {EndsAt}.", userId, areas, elevation.EndsAt);
        return ToDto(available, elevation);
    }

    public async Task<Result<AccessElevationDto>> AddElevationAreas(string userId, IReadOnlyCollection<ElevationArea> areas, CancellationToken cancellationToken)
    {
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

        var user = await _db.Users.FirstAsync(u => u.Id == userId, cancellationToken);
        user.RecordElevationAreasAdded(added, [.. elevation.Areas], CurrentActor(), now);

        if (!await SaveElevation(user, cancellationToken))
            return Result.Failure<AccessElevationDto>(ElevationChanged);

        _logger.LogInformation("User {UserId} added {Areas} to their elevation.", userId, added);
        return ToDto(available, elevation);
    }

    public async Task EndElevation(string userId, CancellationToken cancellationToken)
    {
        // Retried rather than refused: whatever another browser just changed, the user asked for the access to stop.
        for (var attempt = 0; attempt < 3; attempt++)
        {
            var now = _dateTimeProvider.Now;
            var elevation = await _db.AccessElevations.FirstOrDefaultAsync(e => e.UserId == userId, cancellationToken);
            if (elevation is null || !elevation.IsActiveAt(now))
                return;

            elevation.EndsAt = now;

            var user = await _db.Users.FirstAsync(u => u.Id == userId, cancellationToken);
            user.RecordElevationEnd([.. elevation.Areas], CurrentActor(), now);

            if (await SaveElevation(user, cancellationToken))
            {
                _logger.LogInformation("User {UserId} ended their elevation.", userId);
                return;
            }
        }

        throw new ConflictException(ElevationChanged);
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

    /// <summary>
    /// Saves the elevation with the event recording it. False when another browser changed it first; nothing is then
    /// saved, and nothing is left tracked for a later save to pick up.
    /// </summary>
    private async Task<bool> SaveElevation(ApplicationUser user, CancellationToken cancellationToken)
    {
        try
        {
            await _db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException || ex.IsUniqueViolation())
        {
            user.ClearDomainEvents();
            foreach (var entry in _db.ChangeTracker.Entries<AccessElevation>().ToList())
                entry.State = EntityState.Detached;

            return false;
        }
    }

    private AccessElevationDto ToDto(IReadOnlyList<ElevationArea> available, AccessElevation? elevation)
    {
        // An area whose permission a role change took away is elevated in name only.
        var areas = elevation is null ? [] : elevation.Areas.Where(available.Contains).ToList();

        return new AccessElevationDto
        {
            AvailableAreas = [.. available.Select(a => new ElevationAreaDto(a, a.GetDisplayName(), a.GetDisplayDescription(), ApplicationPermissions.PermissionFor(a)))],
            Durations = [.. Enum.GetValues<ElevationDuration>().Select(d => new ElevationDurationDto(d, d.GetDisplayName()))],
            Active = elevation is not null && areas.Count > 0 && elevation.IsActiveAt(_dateTimeProvider.Now)
                ? new ActiveElevationDto(areas, elevation.Reason, elevation.StartedAt, elevation.EndsAt)
                : null,
        };
    }
}
