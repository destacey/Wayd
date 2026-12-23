using System.Text.Json.Serialization;
using NodaTime;

namespace Wayd.Common.Domain.Events.BusinessOrganizations;

/// <summary>
/// A business organization's end was taken back, as though it had never ended.
/// </summary>
public sealed record BusinessOrganizationReinstatedEvent : DomainEvent<BusinessOrganizationReinstatedEvent>, IDomainEventDescriptor, IRelatedAggregateEvent
{
    public static ActivityCategory ActivityCategory => ActivityCategory.StateChanged;

    [JsonConstructor]
    public BusinessOrganizationReinstatedEvent(
        Guid id,
        int key,
        Guid parentId,
        LocalDate previousEndsOn,
        EventActor actor,
        Instant timestamp)
        : base(actor, "1.0")
    {
        Id = id;
        Key = key;
        ParentId = parentId;
        PreviousEndsOn = previousEndsOn;

        Timestamp = timestamp;
    }

    /// <summary>The organization's id.</summary>
    public Guid Id { get; }

    /// <summary>The organization's key.</summary>
    public int Key { get; }

    /// <summary>The parent it stays beneath.</summary>
    public Guid ParentId { get; }

    /// <summary>The last day it had been given.</summary>
    public LocalDate PreviousEndsOn { get; }

    [JsonIgnore]
    public string AggregateType => "BusinessOrganization";

    [JsonIgnore]
    public Guid AggregateId => Id;

    /// <summary>The parent, whose activity shows it keeping the child.</summary>
    [JsonIgnore]
    public IReadOnlyCollection<AggregateReference> RelatedAggregates => [new(AggregateType, ParentId)];
}
