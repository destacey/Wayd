using System.Text.Json;
using NodaTime;
using Wayd.Common.Domain.Activities;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Events.Identity;
using Wayd.Tests.Shared.Extensions;

namespace Wayd.Common.Application.Tests.Infrastructure;

/// <summary>Files elevation events in a fake activity log, with payloads as the real log stores them.</summary>
internal sealed class ElevationLogEntries(FakeWaydDbContext dbContext)
{
    private long _nextId = 1;

    public long Started(Guid userId, Instant at, int hours, string reason, params string[] areas) =>
        Add(nameof(ApplicationUserElevationStartedEvent), userId, userId, at, new { userId, areas, reason, endsAt = (at + Duration.FromHours(hours)).ToString() });

    public void AreasAdded(Guid userId, Instant at, string[] added, params string[] areas) =>
        Add(nameof(ApplicationUserElevationAreasAddedEvent), userId, userId, at, new { userId, added, areas });

    public void Ended(Guid userId, Instant at, Guid? by, params string[] areas) =>
        Add(nameof(ApplicationUserElevationEndedEvent), userId, by, at, new { userId, areas });

    public void Other(Guid userId, Instant at) => Add("ApplicationUserActivatedEvent", userId, userId, at, new { userId });

    /// <summary>A started entry with a payload written out in full, as one stored long ago.</summary>
    public long StartedWithPayload(Guid userId, Instant at, string payload) =>
        Add(nameof(ApplicationUserElevationStartedEvent), userId, userId, at, payload);

    private long Add(string eventType, Guid userId, Guid? by, Instant at, object payload) =>
        Add(eventType, userId, by, at, JsonSerializer.Serialize(payload));

    private long Add(string eventType, Guid userId, Guid? by, Instant at, string payload)
    {
        var entry = new ActivityLogEntry(
            Guid.NewGuid(), eventType, ActivityCategory.Access, "Identity", "ApplicationUser", userId,
            by is { } actor ? EventActor.User(actor.ToString()) : EventActor.System, at, 0, null, payload);
        entry.SetPrivate(e => e.Id, _nextId++);
        dbContext.ActivityLogs.Add(entry);
        return entry.Id;
    }
}
