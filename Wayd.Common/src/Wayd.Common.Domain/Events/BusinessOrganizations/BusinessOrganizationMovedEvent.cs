using System.Text.Json.Serialization;
using NodaTime;

namespace Wayd.Common.Domain.Events.BusinessOrganizations;

/// <summary>
/// A business organization was given another parent from a day, past or future.
/// </summary>
/// <remarks>Recorded when the move is entered. Nothing is raised on the day a future move takes effect.</remarks>
public sealed record BusinessOrganizationMovedEvent : DomainEvent<BusinessOrganizationMovedEvent>, IDomainEventDescriptor, IRelatedAggregateEvent
{
    public static ActivityCategory ActivityCategory => ActivityCategory.Updated;

    [JsonConstructor]
    public BusinessOrganizationMovedEvent(
        Guid id,
        int key,
        Guid fromParentId,
        Guid toParentId,
        LocalDate effectiveOn,
        IReadOnlyList<BusinessOrganizationParentPeriodValues> parentPeriods,
        IReadOnlyList<BusinessOrganizationParentPeriodValues> previousParentPeriods,
        EventActor actor,
        Instant timestamp)
        : base(actor, "1.0")
    {
        Id = id;
        Key = key;
        FromParentId = fromParentId;
        ToParentId = toParentId;
        EffectiveOn = effectiveOn;
        ParentPeriods = parentPeriods;
        PreviousParentPeriods = previousParentPeriods;

        Timestamp = timestamp;
    }

    /// <summary>The organization's id.</summary>
    public Guid Id { get; }

    /// <summary>The organization's key.</summary>
    public int Key { get; }

    /// <summary>The parent it leaves.</summary>
    public Guid FromParentId { get; }

    /// <summary>The parent it joins.</summary>
    public Guid ToParentId { get; }

    /// <summary>The first day beneath the new parent.</summary>
    public LocalDate EffectiveOn { get; }

    /// <summary>All its parent periods after the change, in date order.</summary>
    public IReadOnlyList<BusinessOrganizationParentPeriodValues> ParentPeriods { get; }

    /// <summary>All its parent periods before the change, in date order.</summary>
    public IReadOnlyList<BusinessOrganizationParentPeriodValues> PreviousParentPeriods { get; }

    [JsonIgnore]
    public string AggregateType => "BusinessOrganization";

    [JsonIgnore]
    public Guid AggregateId => Id;

    /// <summary>Both parents, whose activity shows them losing and gaining a child.</summary>
    [JsonIgnore]
    public IReadOnlyCollection<AggregateReference> RelatedAggregates => [new(AggregateType, FromParentId), new(AggregateType, ToParentId)];
}
