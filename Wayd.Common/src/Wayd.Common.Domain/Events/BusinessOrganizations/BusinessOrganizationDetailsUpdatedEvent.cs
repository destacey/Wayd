using System.Text.Json.Serialization;
using NodaTime;
using Wayd.Common.Domain.BusinessOrganizations;

namespace Wayd.Common.Domain.Events.BusinessOrganizations;

/// <summary>
/// A business organization's name, code, description or level label changed.
/// </summary>
public sealed record BusinessOrganizationDetailsUpdatedEvent : DomainEvent<BusinessOrganizationDetailsUpdatedEvent>, IDomainEventDescriptor, IAggregateEvent
{
    public static ActivityCategory ActivityCategory => ActivityCategory.Updated;

    [JsonConstructor]
    public BusinessOrganizationDetailsUpdatedEvent(
        Guid id,
        int key,
        string name,
        BusinessOrganizationCode code,
        string? description,
        Guid? levelLabelId,
        BusinessOrganizationDetailsValues previous,
        EventActor actor,
        Instant timestamp)
        : base(actor, "1.0")
    {
        Id = id;
        Key = key;
        Name = name;
        Code = code;
        Description = description;
        LevelLabelId = levelLabelId;
        Previous = previous;

        Timestamp = timestamp;
    }

    /// <summary>The organization's id.</summary>
    public Guid Id { get; }

    /// <summary>The organization's key.</summary>
    public int Key { get; }

    /// <summary>The name after the edit.</summary>
    public string Name { get; }

    /// <summary>The code after the edit.</summary>
    public BusinessOrganizationCode Code { get; }

    /// <summary>The description after the edit.</summary>
    public string? Description { get; }

    /// <summary>The level label after the edit.</summary>
    public Guid? LevelLabelId { get; }

    /// <summary>What the edit replaced.</summary>
    public BusinessOrganizationDetailsValues Previous { get; }

    [JsonIgnore]
    public string AggregateType => "BusinessOrganization";

    [JsonIgnore]
    public Guid AggregateId => Id;
}
