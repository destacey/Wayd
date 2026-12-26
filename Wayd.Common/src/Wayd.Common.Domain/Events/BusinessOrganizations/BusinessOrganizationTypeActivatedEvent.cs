using System.Text.Json.Serialization;
using NodaTime;

namespace Wayd.Common.Domain.Events.BusinessOrganizations;

/// <summary>
/// An organization type is offered to business organizations again.
/// </summary>
public sealed record BusinessOrganizationTypeActivatedEvent : DomainEvent<BusinessOrganizationTypeActivatedEvent>, IDomainEventDescriptor, IAggregateEvent
{
    public static ActivityCategory ActivityCategory => ActivityCategory.StateChanged;

    [JsonConstructor]
    public BusinessOrganizationTypeActivatedEvent(
        Guid id,
        EventActor actor,
        Instant timestamp)
        : base(actor, "1.0")
    {
        Id = id;

        Timestamp = timestamp;
    }

    /// <summary>The type's id.</summary>
    public Guid Id { get; }

    [JsonIgnore]
    public string AggregateType => "BusinessOrganizationType";

    [JsonIgnore]
    public Guid AggregateId => Id;
}
