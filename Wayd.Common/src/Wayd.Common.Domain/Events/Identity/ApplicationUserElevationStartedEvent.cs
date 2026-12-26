using System.Text.Json.Serialization;
using NodaTime;

namespace Wayd.Common.Domain.Events.Identity;

/// <summary>
/// A user turned on admin access to the hidden records of one or more areas, for a limited time.
/// </summary>
public sealed record ApplicationUserElevationStartedEvent : DomainEvent<ApplicationUserElevationStartedEvent>, IDomainEventDescriptor, IAggregateEvent
{
    public static ActivityCategory ActivityCategory => ActivityCategory.Access;

    public ApplicationUserElevationStartedEvent(string userId, ElevationArea[] areas, string reason, Instant endsAt, EventActor actor, Instant timestamp)
        : base(actor, "1.0")
    {
        UserId = userId;
        Areas = areas;
        Reason = reason;
        EndsAt = endsAt;

        Timestamp = timestamp;
    }

    public string UserId { get; }

    /// <summary>The areas elevated, in order.</summary>
    public ElevationArea[] Areas { get; }

    /// <summary>Why the user needed the access, in their words.</summary>
    public string Reason { get; }

    /// <summary>When the access ends unless it is ended early. Nothing further is recorded when it runs out.</summary>
    public Instant EndsAt { get; }

    [JsonIgnore]
    public string AggregateType => "ApplicationUser";
    [JsonIgnore]
    public Guid AggregateId => Guid.Parse(UserId);
}
