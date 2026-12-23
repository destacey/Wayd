using System.Text.Json.Serialization;
using NodaTime;
using Wayd.Common.Domain.BusinessOrganizations;

namespace Wayd.Common.Domain.Events.BusinessOrganizations;

/// <summary>
/// A business organization nothing had ever referred to was deleted.
/// </summary>
public sealed record BusinessOrganizationDeletedEvent : DomainEvent<BusinessOrganizationDeletedEvent>, IDomainEventDescriptor, IRelatedAggregateEvent
{
    public static ActivityCategory ActivityCategory => ActivityCategory.Removed;

    [JsonConstructor]
    public BusinessOrganizationDeletedEvent(
        Guid id,
        int key,
        string name,
        BusinessOrganizationCode code,
        Guid parentId,
        EventActor actor,
        Instant timestamp)
        : base(actor, "1.0")
    {
        Id = id;
        Key = key;
        Name = name;
        Code = code;
        ParentId = parentId;

        Timestamp = timestamp;
    }

    /// <summary>The organization's id.</summary>
    public Guid Id { get; }

    /// <summary>The organization's key.</summary>
    public int Key { get; }

    /// <summary>What it was called, since the record is gone.</summary>
    public string Name { get; }

    /// <summary>The code it had.</summary>
    public BusinessOrganizationCode Code { get; }

    /// <summary>Its last parent.</summary>
    public Guid ParentId { get; }

    [JsonIgnore]
    public string AggregateType => "BusinessOrganization";

    [JsonIgnore]
    public Guid AggregateId => Id;

    /// <summary>The parent, whose activity shows it losing a child.</summary>
    [JsonIgnore]
    public IReadOnlyCollection<AggregateReference> RelatedAggregates => [new(AggregateType, ParentId)];
}
