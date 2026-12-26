using System.Text.Json.Serialization;
using NodaTime;

namespace Wayd.Common.Domain.Events.Identity;

/// <summary>
/// A user added areas to the admin access they already had turned on. When it ends did not change.
/// </summary>
public sealed record ApplicationUserElevationAreasAddedEvent : DomainEvent<ApplicationUserElevationAreasAddedEvent>, IDomainEventDescriptor, IAggregateEvent
{
    public static ActivityCategory ActivityCategory => ActivityCategory.Access;

    public ApplicationUserElevationAreasAddedEvent(string userId, ElevationArea[] added, ElevationArea[] areas, EventActor actor, Instant timestamp)
        : base(actor, "1.0")
    {
        UserId = userId;
        Added = added;
        Areas = areas;

        Timestamp = timestamp;
    }

    public string UserId { get; }

    /// <summary>The areas added, in order.</summary>
    public ElevationArea[] Added { get; }

    /// <summary>Every area elevated after the change, in order.</summary>
    public ElevationArea[] Areas { get; }

    [JsonIgnore]
    public string AggregateType => "ApplicationUser";
    [JsonIgnore]
    public Guid AggregateId => Guid.Parse(UserId);
}
