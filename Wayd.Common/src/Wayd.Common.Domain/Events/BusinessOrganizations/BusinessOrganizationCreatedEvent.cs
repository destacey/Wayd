using System.Text.Json.Serialization;
using NodaTime;
using Wayd.Common.Domain.BusinessOrganizations;

namespace Wayd.Common.Domain.Events.BusinessOrganizations;

/// <summary>
/// A business organization was created.
/// </summary>
public sealed record BusinessOrganizationCreatedEvent : DomainEvent<BusinessOrganizationCreatedEvent>, IDomainEventDescriptor, IRelatedAggregateEvent
{
    public static ActivityCategory ActivityCategory => ActivityCategory.Created;

    [JsonConstructor]
    public BusinessOrganizationCreatedEvent(
        Guid id,
        int key,
        string name,
        BusinessOrganizationCode code,
        string? description,
        Guid? levelLabelId,
        Guid? parentId,
        LocalDate? startsOn,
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
        ParentId = parentId;
        StartsOn = startsOn;

        Timestamp = timestamp;
    }

    /// <summary>The organization's id.</summary>
    public Guid Id { get; }

    /// <summary>The organization's key.</summary>
    public int Key { get; }

    /// <summary>What it was called.</summary>
    public string Name { get; }

    /// <summary>Its short code.</summary>
    public BusinessOrganizationCode Code { get; }

    /// <summary>What it is for.</summary>
    public string? Description { get; }

    /// <summary>The level label it was given.</summary>
    public Guid? LevelLabelId { get; }

    /// <summary>The parent it was created beneath; null for the top of the tree.</summary>
    public Guid? ParentId { get; }

    /// <summary>The first day it is in the tree; null for the top of the tree, which always is.</summary>
    public LocalDate? StartsOn { get; }

    [JsonIgnore]
    public string AggregateType => "BusinessOrganization";

    [JsonIgnore]
    public Guid AggregateId => Id;

    /// <summary>The parent, whose activity shows it gaining a child.</summary>
    [JsonIgnore]
    public IReadOnlyCollection<AggregateReference> RelatedAggregates => ParentId is { } parentId ? [new(AggregateType, parentId)] : [];
}
