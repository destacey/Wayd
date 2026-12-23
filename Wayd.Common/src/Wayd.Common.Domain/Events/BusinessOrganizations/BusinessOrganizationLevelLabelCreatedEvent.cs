using System.Text.Json.Serialization;
using NodaTime;

namespace Wayd.Common.Domain.Events.BusinessOrganizations;

/// <summary>
/// A business organization level label was defined.
/// </summary>
public sealed record BusinessOrganizationLevelLabelCreatedEvent : DomainEvent<BusinessOrganizationLevelLabelCreatedEvent>, IDomainEventDescriptor, IAggregateEvent
{
    public static ActivityCategory ActivityCategory => ActivityCategory.Created;

    [JsonConstructor]
    public BusinessOrganizationLevelLabelCreatedEvent(
        Guid id,
        string name,
        string? description,
        int order,
        EventActor actor,
        Instant timestamp)
        : base(actor, "1.0")
    {
        Id = id;
        Name = name;
        Description = description;
        Order = order;

        Timestamp = timestamp;
    }

    /// <summary>The label's id.</summary>
    public Guid Id { get; }

    /// <summary>What the label is called.</summary>
    public string Name { get; }

    /// <summary>What the label is for.</summary>
    public string? Description { get; }

    /// <summary>Its position in the list, lowest first.</summary>
    public int Order { get; }

    [JsonIgnore]
    public string AggregateType => "BusinessOrganizationLevelLabel";

    [JsonIgnore]
    public Guid AggregateId => Id;
}
