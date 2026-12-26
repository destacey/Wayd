using System.Text.Json.Serialization;
using NodaTime;

namespace Wayd.Common.Domain.Events.BusinessOrganizations;

/// <summary>
/// A business organization type was defined.
/// </summary>
public sealed record BusinessOrganizationTypeCreatedEvent : DomainEvent<BusinessOrganizationTypeCreatedEvent>, IDomainEventDescriptor, IAggregateEvent
{
    public static ActivityCategory ActivityCategory => ActivityCategory.Created;

    [JsonConstructor]
    public BusinessOrganizationTypeCreatedEvent(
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

    /// <summary>The type's id.</summary>
    public Guid Id { get; }

    /// <summary>What the type is called.</summary>
    public string Name { get; }

    /// <summary>What the type is for.</summary>
    public string? Description { get; }

    /// <summary>Its position in the list, lowest first.</summary>
    public int Order { get; }

    [JsonIgnore]
    public string AggregateType => "BusinessOrganizationType";

    [JsonIgnore]
    public Guid AggregateId => Id;
}
