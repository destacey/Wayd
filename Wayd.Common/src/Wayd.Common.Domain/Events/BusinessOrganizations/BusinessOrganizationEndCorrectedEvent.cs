using System.Text.Json.Serialization;
using NodaTime;

namespace Wayd.Common.Domain.Events.BusinessOrganizations;

/// <summary>
/// A business organization's last day had been recorded wrongly and was rewritten.
/// </summary>
public sealed record BusinessOrganizationEndCorrectedEvent : DomainEvent<BusinessOrganizationEndCorrectedEvent>, IDomainEventDescriptor, IRelatedAggregateEvent
{
    public static ActivityCategory ActivityCategory => ActivityCategory.Updated;

    [JsonConstructor]
    public BusinessOrganizationEndCorrectedEvent(
        Guid id,
        int key,
        Guid parentId,
        LocalDate fromEndsOn,
        LocalDate toEndsOn,
        EventActor actor,
        Instant timestamp)
        : base(actor, "1.0")
    {
        Id = id;
        Key = key;
        ParentId = parentId;
        FromEndsOn = fromEndsOn;
        ToEndsOn = toEndsOn;

        Timestamp = timestamp;
    }

    /// <summary>The organization's id.</summary>
    public Guid Id { get; }

    /// <summary>The organization's key.</summary>
    public int Key { get; }

    /// <summary>The parent it is beneath until its last day.</summary>
    public Guid ParentId { get; }

    /// <summary>The last day it had before.</summary>
    public LocalDate FromEndsOn { get; }

    /// <summary>The last day it has now.</summary>
    public LocalDate ToEndsOn { get; }

    [JsonIgnore]
    public string AggregateType => "BusinessOrganization";

    [JsonIgnore]
    public Guid AggregateId => Id;

    /// <summary>The parent, whose activity shows when the child leaves it.</summary>
    [JsonIgnore]
    public IReadOnlyCollection<AggregateReference> RelatedAggregates => [new(AggregateType, ParentId)];
}
