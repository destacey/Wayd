using System.Text.Json.Serialization;
using NodaTime;

namespace Wayd.Common.Domain.Events.Identity;

/// <summary>
/// A user approved an external application's request to connect to Wayd as them.
/// </summary>
/// <remarks>
/// Carries the application's identifier and not its name, which is only its own claim about itself.
/// </remarks>
public sealed record ApplicationUserConnectedApplicationApprovedEvent : DomainEvent<ApplicationUserConnectedApplicationApprovedEvent>, IDomainEventDescriptor, IAggregateEvent
{
    public static ActivityCategory ActivityCategory => ActivityCategory.Access;

    public ApplicationUserConnectedApplicationApprovedEvent(string userId, string clientId, TokenScope scope, EventActor actor, Instant timestamp)
        : base(actor, "1.0")
    {
        UserId = userId;
        ClientId = clientId;
        Scope = scope;

        Timestamp = timestamp;
    }

    public string UserId { get; }

    /// <summary>The application's OAuth <c>client_id</c>: the URL of its metadata document.</summary>
    public string ClientId { get; }

    /// <summary>The access the user granted, which may be narrower than the application asked for.</summary>
    public TokenScope Scope { get; }

    [JsonIgnore]
    public string AggregateType => "ApplicationUser";
    [JsonIgnore]
    public Guid AggregateId => Guid.Parse(UserId);
}
