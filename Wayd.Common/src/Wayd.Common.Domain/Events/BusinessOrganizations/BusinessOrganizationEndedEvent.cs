using System.Text.Json.Serialization;
using NodaTime;

namespace Wayd.Common.Domain.Events.BusinessOrganizations;

/// <summary>
/// A business organization was given a last day in the tree, past or future.
/// </summary>
/// <remarks>Recorded when the end is entered. Nothing is raised on the day itself.</remarks>
public sealed record BusinessOrganizationEndedEvent : DomainEvent<BusinessOrganizationEndedEvent>, IDomainEventDescriptor, IRelatedAggregateEvent
{
    public static ActivityCategory ActivityCategory => ActivityCategory.StateChanged;

    [JsonConstructor]
    public BusinessOrganizationEndedEvent(
        Guid id,
        int key,
        Guid parentId,
        LocalDate endsOn,
        EventActor actor,
        Instant timestamp)
        : base(actor, "1.0")
    {
        Id = id;
        Key = key;
        ParentId = parentId;
        EndsOn = endsOn;

        Timestamp = timestamp;
    }

    /// <summary>The organization's id.</summary>
    public Guid Id { get; }

    /// <summary>The organization's key.</summary>
    public int Key { get; }

    /// <summary>The parent it is beneath on its last day.</summary>
    public Guid ParentId { get; }

    /// <summary>Its last day in the tree.</summary>
    public LocalDate EndsOn { get; }

    [JsonIgnore]
    public string AggregateType => "BusinessOrganization";

    [JsonIgnore]
    public Guid AggregateId => Id;

    /// <summary>The parent, whose activity shows it losing a child.</summary>
    [JsonIgnore]
    public IReadOnlyCollection<AggregateReference> RelatedAggregates => [new(AggregateType, ParentId)];
}
