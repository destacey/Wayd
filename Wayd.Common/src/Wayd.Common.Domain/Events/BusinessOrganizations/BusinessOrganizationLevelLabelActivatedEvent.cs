using System.Text.Json.Serialization;
using NodaTime;

namespace Wayd.Common.Domain.Events.BusinessOrganizations;

/// <summary>
/// A level label is offered to business organizations again.
/// </summary>
public sealed record BusinessOrganizationLevelLabelActivatedEvent : DomainEvent<BusinessOrganizationLevelLabelActivatedEvent>, IDomainEventDescriptor, IAggregateEvent
{
    public static ActivityCategory ActivityCategory => ActivityCategory.StateChanged;

    [JsonConstructor]
    public BusinessOrganizationLevelLabelActivatedEvent(
        Guid id,
        EventActor actor,
        Instant timestamp)
        : base(actor, "1.0")
    {
        Id = id;

        Timestamp = timestamp;
    }

    /// <summary>The label's id.</summary>
    public Guid Id { get; }

    [JsonIgnore]
    public string AggregateType => "BusinessOrganizationLevelLabel";

    [JsonIgnore]
    public Guid AggregateId => Id;
}
