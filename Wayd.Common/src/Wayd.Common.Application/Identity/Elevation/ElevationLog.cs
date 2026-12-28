using System.Text.Json;
using System.Text.Json.Serialization;
using NodaTime.Serialization.SystemTextJson;
using Wayd.Common.Application.Identity.Elevation.Dtos;
using Wayd.Common.Application.Persistence;
using Wayd.Common.Domain.Activities;
using Wayd.Common.Domain.Authorization;
using Wayd.Common.Domain.Events.Identity;

namespace Wayd.Common.Application.Identity.Elevation;

/// <summary>
/// Reads elevations back from the activity log, the only place that keeps more than each user's latest one.
/// </summary>
/// <remarks>
/// An elevation is its started entry together with the user's entries up to their next started one. Nothing is
/// recorded when one runs out, so that is worked out from the end it was started with.
/// </remarks>
internal static class ElevationLog
{
    // Constants, so they reach SQL as literals: the filtered index on started entries and added areas is used only for those.
    private const string Started = nameof(ApplicationUserElevationStartedEvent);
    private const string AreasAdded = nameof(ApplicationUserElevationAreasAddedEvent);
    private const string Ended = nameof(ApplicationUserElevationEndedEvent);

    /// <summary>
    /// Longer than any elevation has ever lasted. Fixed rather than taken from <see cref="ElevationDuration"/>, whose
    /// longest value may one day be shorter than one already recorded.
    /// </summary>
    internal static readonly Duration Longest = Duration.FromDays(1);

    private static readonly JsonSerializerOptions _jsonOptions = new JsonSerializerOptions
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    }.ConfigureForNodaTime(DateTimeZoneProviders.Tzdb);

    /// <summary>The entry each elevation started with.</summary>
    public static IQueryable<ActivityLogEntry> StartedElevations(this IActivityLogDbContext db) =>
        db.ActivityLogs.AsNoTracking().Where(a => a.EventType == Started);

    /// <summary>The entries of the elevations that have ended by <paramref name="now"/>.</summary>
    public static async Task<IQueryable<ActivityLogEntry>> EndedElevations(
        this IActivityLogDbContext db, Instant now, CancellationToken cancellationToken)
    {
        // Whether a recent one has ended depends on later entries, which a query over the started ones cannot follow.
        // Those known to have ended are let in, not those still on left out: one saved since this read would be in
        // neither list.
        var endedRecently = (await db.ReadRecent(now, cancellationToken))
            .Where(e => e.Ending is not null)
            .Select(e => e.Id)
            .ToList();
        var recentSince = now - Longest;

        return db.StartedElevations().Where(s => s.Timestamp <= recentSince || endedRecently.Contains(s.Id));
    }

    /// <summary>The entries as the rows the history is filtered and sorted by.</summary>
    public static IQueryable<ElevationHistoryRow> AsHistoryRows(this IQueryable<ActivityLogEntry> started, IWaydDbContext db)
    {
        var users = db.WaydUsers;
        return started.Select(s => new ElevationHistoryRow
        {
            Started = s,
            PersonLabel = users
                .Where(u => u.Id == s.AggregateId.ToString())
                .Select(u => string.IsNullOrWhiteSpace(u.DisplayName) ? "Unnamed user" : u.DisplayName!.Trim())
                .FirstOrDefault() ?? "Deleted user",
            IsNamed = users.Any(u => u.Id == s.AggregateId.ToString() && !string.IsNullOrWhiteSpace(u.DisplayName)),
        });
    }

    /// <summary>The elevations that covered the area, from the start or once it was added.</summary>
    public static async Task<IQueryable<ActivityLogEntry>> Covering(
        this IQueryable<ActivityLogEntry> started, ElevationArea area, IActivityLogDbContext db, CancellationToken cancellationToken)
    {
        // Matched as an array element. A quote inside the reason is escaped, and the reason itself follows a colon,
        // so neither pattern can match what the person wrote.
        var code = JsonNamingPolicy.CamelCase.ConvertName(area.ToString());
        var first = $"[\"{code}\"";
        var later = $",\"{code}\"";

        // Read on its own: joined to the condition below, SQL Server compares every elevation with every added area.
        var addedTo = await db.ActivityLogs
            .Where(a => a.EventType == AreasAdded && (a.Payload.Contains(first) || a.Payload.Contains(later)))
            .Select(a => db.ActivityLogs
                .Where(s => s.AggregateId == a.AggregateId && s.AggregateType == a.AggregateType && s.EventType == Started && s.Timestamp <= a.Timestamp)
                .OrderByDescending(s => s.Timestamp)
                .ThenByDescending(s => s.Ordinal)
                .Select(s => s.Id)
                .FirstOrDefault())
            .Distinct()
            .ToListAsync(cancellationToken);

        return started.Where(s => s.Payload.Contains(first) || s.Payload.Contains(later) || addedTo.Contains(s.Id));
    }

    /// <summary>
    /// The elevations started less than <see cref="Longest"/> before <paramref name="now"/>, ended or not. Every
    /// earlier one has ended.
    /// </summary>
    public static async Task<List<RecordedElevation>> ReadRecent(this IActivityLogDbContext db, Instant now, CancellationToken cancellationToken)
    {
        var earliest = now - Longest;
        var started = await db.StartedElevations()
            .Where(s => s.Timestamp > earliest)
            .ToListAsync(cancellationToken);

        return await db.Read(started, now, cancellationToken);
    }

    /// <summary>The elevation each entry started, in the order given, as it stands at <paramref name="now"/>.</summary>
    public static async Task<List<RecordedElevation>> Read(
        this IActivityLogDbContext db, IReadOnlyCollection<ActivityLogEntry> started, Instant now, CancellationToken cancellationToken)
    {
        if (started.Count == 0)
            return [];

        var userIds = started.Select(s => s.AggregateId).Distinct().ToList();
        var from = started.Min(s => s.Timestamp);
        var to = started.Max(s => Payload<StartedPayload>(s).EndsAt);
        var entries = await db.ActivityLogs
            .AsNoTracking()
            .Where(a => userIds.Contains(a.AggregateId) && a.Timestamp >= from && a.Timestamp <= to
                && (a.EventType == Started || a.EventType == AreasAdded || a.EventType == Ended))
            .OrderBy(a => a.Timestamp)
            .ThenBy(a => a.Ordinal)
            .ThenBy(a => a.Id)
            .ToListAsync(cancellationToken);

        var byUser = entries.ToLookup(e => e.AggregateId);
        return [.. started.Select(s => Read(s, byUser[s.AggregateId], now))];
    }

    private static RecordedElevation Read(ActivityLogEntry started, IEnumerable<ActivityLogEntry> ofUser, Instant now)
    {
        var later = ofUser.SkipWhile(e => e.Id != started.Id).Skip(1).ToList();
        var own = later.TakeWhile(e => e.EventType != Started).ToList();
        var next = later.Find(e => e.EventType == Started);
        var ended = own.Find(e => e.EventType == Ended);
        var start = Payload<StartedPayload>(started);

        var (endsAt, ending) = ended is not null ? (ended.Timestamp, ElevationEnding.EndedEarly)
            : next is not null && next.Timestamp < start.EndsAt ? (next.Timestamp, ElevationEnding.Replaced)
            : (start.EndsAt, start.EndsAt <= now ? ElevationEnding.RanOut : (ElevationEnding?)null);

        return new RecordedElevation(
            started.Id,
            started.AggregateId,
            [
                .. start.Areas.Select(a => new RecordedElevationAreaDto(a, a.GetDisplayName(), null)),
                .. own.Where(e => e.EventType == AreasAdded).SelectMany(e =>
                    Payload<AreasAddedPayload>(e).Added.Select(a => new RecordedElevationAreaDto(a, a.GetDisplayName(), e.Timestamp))),
            ],
            start.Reason,
            started.Timestamp,
            endsAt,
            ending,
            // The system acts under an account id of its own, which is no person's.
            ended is { ActorKind: not EventActorKind.System } && Guid.TryParse(ended.UserId, out var endedBy) ? endedBy : null);
    }

    /// <summary>The elevations with the people they name.</summary>
    public static async Task<List<RecordedElevationDto>> WithPeople(
        this IWaydDbContext db, IReadOnlyCollection<RecordedElevation> elevations, CancellationToken cancellationToken)
    {
        var people = await db.ReadPeople(
            [.. elevations.Select(e => e.UserId).Concat(elevations.Select(e => e.EndedById).OfType<Guid>()).Distinct()], cancellationToken);

        return [.. elevations.Select(e => new RecordedElevationDto
        {
            Id = e.Id,
            Person = people[e.UserId],
            Areas = e.Areas,
            Reason = e.Reason,
            StartedAt = e.StartedAt,
            EndsAt = e.EndsAt,
            Ending = e.Ending,
            EndedBy = e.EndedById is { } endedBy ? people[endedBy] : null,
        })];
    }

    /// <summary>
    /// A person for every id. An account without a name is not named by its username, usually an email address, which
    /// the reader may not be allowed to see.
    /// </summary>
    public static async Task<Dictionary<Guid, ElevationPersonDto>> ReadPeople(
        this IWaydDbContext db, IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken)
    {
        var ids = userIds.Select(id => id.ToString()).ToList();
        var names = await db.WaydUsers
            .AsNoTracking()
            .Where(u => ids.Contains(u.Id))
            .Select(u => new { u.Id, u.DisplayName })
            .ToDictionaryAsync(u => Guid.Parse(u.Id), u => (u.DisplayName ?? string.Empty).Trim(), cancellationToken);

        return userIds.ToDictionary(id => id, id => new ElevationPersonDto(id, names.GetValueOrDefault(id)));
    }

    private static T Payload<T>(ActivityLogEntry entry) => JsonSerializer.Deserialize<T>(entry.Payload, _jsonOptions)!;

    /// <summary>What is read of <see cref="ApplicationUserElevationStartedEvent"/>, whose own constructor takes values the payload leaves out.</summary>
    private sealed record StartedPayload(ElevationArea[] Areas, string Reason, Instant EndsAt);

    /// <summary>What is read of <see cref="ApplicationUserElevationAreasAddedEvent"/>.</summary>
    private sealed record AreasAddedPayload(ElevationArea[] Added);
}

/// <summary>An elevation as the log tells it, naming people by id. <see cref="RecordedElevationDto"/> describes each part.</summary>
internal sealed record RecordedElevation(
    long Id,
    Guid UserId,
    IReadOnlyList<RecordedElevationAreaDto> Areas,
    string Reason,
    Instant StartedAt,
    Instant EndsAt,
    ElevationEnding? Ending,
    Guid? EndedById);
