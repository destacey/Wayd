using System.Text.Json.Serialization;
using NodaTime;

namespace Wayd.Common.Domain.Events.Identity;

/// <summary>
/// A user's admin access ended before it ran out: they turned it off, or their account was deactivated or lost a
/// role it rested on, in which case the actor is whoever made that change.
/// </summary>
public sealed record ApplicationUserElevationEndedEvent : DomainEvent<ApplicationUserElevationEndedEvent>, IDomainEventDescriptor, IAggregateEvent
{
    public static ActivityCategory ActivityCategory => ActivityCategory.Access;

    public ApplicationUserElevationEndedEvent(string userId, ElevationArea[] areas, EventActor actor, Instant timestamp)
        : base(actor, "1.0")
    {
        UserId = userId;
        Areas = areas;

        Timestamp = timestamp;
    }

    public string UserId { get; }

    /// <summary>The areas that were elevated, in order.</summary>
    public ElevationArea[] Areas { get; }

    [JsonIgnore]
    public string AggregateType => "ApplicationUser";
    [JsonIgnore]
    public Guid AggregateId => Guid.Parse(UserId);
}
