using System.Text.Json.Serialization;
using NodaTime;

namespace Wayd.Common.Domain.Events.BusinessOrganizations;

/// <summary>
/// A move was taken back, so the parent before it runs on in its place.
/// </summary>
public sealed record BusinessOrganizationMoveCanceledEvent : DomainEvent<BusinessOrganizationMoveCanceledEvent>, IDomainEventDescriptor, IRelatedAggregateEvent
{
    public static ActivityCategory ActivityCategory => ActivityCategory.Updated;

    [JsonConstructor]
    public BusinessOrganizationMoveCanceledEvent(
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

    /// <summary>The parent the move had given it.</summary>
    public Guid FromParentId { get; }

    /// <summary>The parent it stays beneath.</summary>
    public Guid ToParentId { get; }

    /// <summary>The day the canceled move took effect, or would have.</summary>
    public LocalDate EffectiveOn { get; }

    /// <summary>All its parent periods after the change, in date order.</summary>
    public IReadOnlyList<BusinessOrganizationParentPeriodValues> ParentPeriods { get; }

    /// <summary>All its parent periods before the change, in date order.</summary>
    public IReadOnlyList<BusinessOrganizationParentPeriodValues> PreviousParentPeriods { get; }

    [JsonIgnore]
    public string AggregateType => "BusinessOrganization";

    [JsonIgnore]
    public Guid AggregateId => Id;

    /// <summary>Both parents, whose activity shows the move being taken back.</summary>
    [JsonIgnore]
    public IReadOnlyCollection<AggregateReference> RelatedAggregates => [new(AggregateType, FromParentId), new(AggregateType, ToParentId)];
}
