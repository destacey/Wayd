using System.Text.Json.Serialization;
using NodaTime;

namespace Wayd.Common.Domain.Events.BusinessOrganizations;

/// <summary>
/// A business organization level label stopped being offered; organizations that have it keep it.
/// </summary>
public sealed record BusinessOrganizationLevelLabelDeactivatedEvent : DomainEvent<BusinessOrganizationLevelLabelDeactivatedEvent>, IDomainEventDescriptor, IAggregateEvent
{
    public static ActivityCategory ActivityCategory => ActivityCategory.StateChanged;

    [JsonConstructor]
    public BusinessOrganizationLevelLabelDeactivatedEvent(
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
