using System.Text.Json.Serialization;
using NodaTime;

namespace Wayd.Common.Domain.Events.BusinessOrganizations;

/// <summary>
/// A record, such as a portfolio, was given another owning business organization from a day, past or future: by someone
/// changing it, or because the organization that owned it ended and handed it over.
/// </summary>
/// <remarks>
/// Recorded when the change is entered. Nothing is raised on the day a future change takes effect, nor when a record's
/// owner changes because its parent did.
/// <para>
/// Listed on the record's own Activity and not on either organization's, which people who cannot see the record read.
/// </para>
/// </remarks>
public sealed record RecordOwnerChangedEvent : DomainEvent<RecordOwnerChangedEvent>, IDomainEventDescriptor, IRelatedAggregateEvent
{
    public static ActivityCategory ActivityCategory => ActivityCategory.Updated;

    [JsonConstructor]
    public RecordOwnerChangedEvent(
        Guid id,
        string subjectType,
        string subjectAggregateType,
        Guid subjectId,
        Guid fromOrganizationId,
        Guid toOrganizationId,
        LocalDate effectiveOn,
        IReadOnlyList<RecordOwnerPeriodValues> periods,
        IReadOnlyList<RecordOwnerPeriodValues> previousPeriods,
        EventActor actor,
        Instant timestamp)
        : base(actor, "1.0")
    {
        Id = id;
        SubjectType = subjectType;
        SubjectAggregateType = subjectAggregateType;
        SubjectId = subjectId;
        FromOrganizationId = fromOrganizationId;
        ToOrganizationId = toOrganizationId;
        EffectiveOn = effectiveOn;
        Periods = periods;
        PreviousPeriods = previousPeriods;

        Timestamp = timestamp;
    }

    /// <summary>The ownership's id.</summary>
    public Guid Id { get; }

    /// <summary>The registered subject type of the record, such as <c>organization.team</c>.</summary>
    public string SubjectType { get; }

    /// <summary>The aggregate type the record's own activity is filed under, such as <c>Team</c>.</summary>
    public string SubjectAggregateType { get; }

    /// <summary>The record's id.</summary>
    public Guid SubjectId { get; }

    /// <summary>
    /// The organization set on this record for that day until now; the root of the tree when none had been set. On a day
    /// the record had a parent it inherited that parent's owner instead, so this is not always who owned it.
    /// </summary>
    public Guid FromOrganizationId { get; }

    /// <summary>The new owner.</summary>
    public Guid ToOrganizationId { get; }

    /// <summary>The first day of the new owner. <see cref="Periods"/> says whether it has a last one.</summary>
    public LocalDate EffectiveOn { get; }

    /// <summary>All the record's owner periods after the change, in date order.</summary>
    public IReadOnlyList<RecordOwnerPeriodValues> Periods { get; }

    /// <summary>All the record's owner periods before the change, in date order; empty when none had been set.</summary>
    public IReadOnlyList<RecordOwnerPeriodValues> PreviousPeriods { get; }

    [JsonIgnore]
    public string AggregateType => "RecordOwnership";

    [JsonIgnore]
    public Guid AggregateId => Id;

    /// <summary>The record, whose activity shows its owner changing.</summary>
    [JsonIgnore]
    public IReadOnlyCollection<AggregateReference> RelatedAggregates => [new(SubjectAggregateType, SubjectId)];
}
