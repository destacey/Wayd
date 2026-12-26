using System.Text.Json.Serialization;
using NodaTime;

namespace Wayd.Common.Domain.Events.BusinessOrganizations;

/// <summary>
/// An organization type no business organization had was deleted.
/// </summary>
public sealed record BusinessOrganizationTypeDeletedEvent : DomainEvent<BusinessOrganizationTypeDeletedEvent>, IDomainEventDescriptor, IAggregateEvent
{
    public static ActivityCategory ActivityCategory => ActivityCategory.Removed;

    [JsonConstructor]
    public BusinessOrganizationTypeDeletedEvent(
        Guid id,
        string name,
        EventActor actor,
        Instant timestamp)
        : base(actor, "1.0")
    {
        Id = id;
        Name = name;

        Timestamp = timestamp;
    }

    /// <summary>The type's id.</summary>
    public Guid Id { get; }

    /// <summary>The type's name when it was deleted, since the record is gone.</summary>
    public string Name { get; }

    [JsonIgnore]
    public string AggregateType => "BusinessOrganizationType";

    [JsonIgnore]
    public Guid AggregateId => Id;
}
