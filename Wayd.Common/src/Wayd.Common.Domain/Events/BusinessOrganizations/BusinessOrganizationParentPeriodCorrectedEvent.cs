using System.Text.Json.Serialization;
using NodaTime;

namespace Wayd.Common.Domain.Events.BusinessOrganizations;

/// <summary>
/// A mistaken parent period was rewritten: the parent it names, the day it starts, or both.
/// </summary>
public sealed record BusinessOrganizationParentPeriodCorrectedEvent : DomainEvent<BusinessOrganizationParentPeriodCorrectedEvent>, IDomainEventDescriptor, IRelatedAggregateEvent
{
    public static ActivityCategory ActivityCategory => ActivityCategory.Updated;

    [JsonConstructor]
    public BusinessOrganizationParentPeriodCorrectedEvent(
        Guid id,
        int key,
        Guid periodId,
        Guid fromParentId,
        Guid toParentId,
        LocalDate fromStart,
        LocalDate toStart,
        IReadOnlyList<BusinessOrganizationParentPeriodValues> parentPeriods,
        IReadOnlyList<BusinessOrganizationParentPeriodValues> previousParentPeriods,
        EventActor actor,
        Instant timestamp)
        : base(actor, "1.0")
    {
        Id = id;
        Key = key;
        PeriodId = periodId;
        FromParentId = fromParentId;
        ToParentId = toParentId;
        FromStart = fromStart;
        ToStart = toStart;
        ParentPeriods = parentPeriods;
        PreviousParentPeriods = previousParentPeriods;

        Timestamp = timestamp;
    }

    /// <summary>The organization's id.</summary>
    public Guid Id { get; }

    /// <summary>The organization's key.</summary>
    public int Key { get; }

    /// <summary>The period that was rewritten. It is gone from <see cref="ParentPeriods"/> when it became part of the one before.</summary>
    public Guid PeriodId { get; }

    /// <summary>The parent it named before.</summary>
    public Guid FromParentId { get; }

    /// <summary>The parent it names now.</summary>
    public Guid ToParentId { get; }

    /// <summary>The day it started before.</summary>
    public LocalDate FromStart { get; }

    /// <summary>The day it starts now.</summary>
    public LocalDate ToStart { get; }

    /// <summary>All its parent periods after the change, in date order.</summary>
    public IReadOnlyList<BusinessOrganizationParentPeriodValues> ParentPeriods { get; }

    /// <summary>All its parent periods before the change, in date order.</summary>
    public IReadOnlyList<BusinessOrganizationParentPeriodValues> PreviousParentPeriods { get; }

    [JsonIgnore]
    public string AggregateType => "BusinessOrganization";

    [JsonIgnore]
    public Guid AggregateId => Id;

    /// <summary>
    /// The parent before and after, and any other whose period changed with it, such as the one before running on longer.
    /// </summary>
    [JsonIgnore]
    public IReadOnlyCollection<AggregateReference> RelatedAggregates =>
        [.. new[] { FromParentId, ToParentId }
            .Concat(PreviousParentPeriods.Except(ParentPeriods).Select(p => p.ParentId))
            .Distinct()
            .Select(id => new AggregateReference(AggregateType, id))];
}
