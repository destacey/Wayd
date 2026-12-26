using System.Text.Json.Serialization;
using NodaTime;

namespace Wayd.Common.Domain.Events.BusinessOrganizations;

/// <summary>
/// A business organization type stopped being offered; organizations that have it keep it.
/// </summary>
public sealed record BusinessOrganizationTypeDeactivatedEvent : DomainEvent<BusinessOrganizationTypeDeactivatedEvent>, IDomainEventDescriptor, IAggregateEvent
{
    public static ActivityCategory ActivityCategory => ActivityCategory.StateChanged;

    [JsonConstructor]
    public BusinessOrganizationTypeDeactivatedEvent(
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
