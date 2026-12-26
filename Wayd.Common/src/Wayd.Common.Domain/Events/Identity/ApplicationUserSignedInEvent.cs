using System.Text.Json.Serialization;
using NodaTime;

namespace Wayd.Common.Domain.Events.Identity;

/// <summary>
/// A user signed in to the web app and a session was opened for them, with a password or through an identity
/// provider. Refreshing that session, or using a personal access token or a connected application, is not a sign-in.
/// </summary>
public sealed record ApplicationUserSignedInEvent : DomainEvent<ApplicationUserSignedInEvent>, IDomainEventDescriptor, IAggregateEvent
{
    public static ActivityCategory ActivityCategory => ActivityCategory.Access;

    public ApplicationUserSignedInEvent(string userId, string loginProvider, EventActor actor, Instant timestamp)
        : base(actor, "1.0")
    {
        UserId = userId;
        LoginProvider = loginProvider;

        Timestamp = timestamp;
    }

    public string UserId { get; }

    /// <summary>The name of the provider the user signed in with, which a later migration may replace on the account.</summary>
    public string LoginProvider { get; }

    [JsonIgnore]
    public string AggregateType => "ApplicationUser";
    [JsonIgnore]
    public Guid AggregateId => Guid.Parse(UserId);
}
