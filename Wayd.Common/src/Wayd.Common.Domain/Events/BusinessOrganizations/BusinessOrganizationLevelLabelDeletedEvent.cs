using System.Text.Json.Serialization;
using NodaTime;

namespace Wayd.Common.Domain.Events.BusinessOrganizations;

/// <summary>
/// A level label no business organization had was deleted.
/// </summary>
public sealed record BusinessOrganizationLevelLabelDeletedEvent : DomainEvent<BusinessOrganizationLevelLabelDeletedEvent>, IDomainEventDescriptor, IAggregateEvent
{
    public static ActivityCategory ActivityCategory => ActivityCategory.Removed;

    [JsonConstructor]
    public BusinessOrganizationLevelLabelDeletedEvent(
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

    /// <summary>The label's id.</summary>
    public Guid Id { get; }

    /// <summary>The label's name when it was deleted, since the record is gone.</summary>
    public string Name { get; }

    [JsonIgnore]
    public string AggregateType => "BusinessOrganizationLevelLabel";

    [JsonIgnore]
    public Guid AggregateId => Id;
}
