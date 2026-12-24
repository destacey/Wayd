using System.Text.Json.Serialization;
using NodaTime;

namespace Wayd.Common.Domain.Events.BusinessOrganizations;

/// <summary>
/// Everything set about who owns a record was removed, because the record was deleted.
/// </summary>
/// <remarks>
/// Listed on the record's own Activity and not on any organization's, which people who cannot see the record read.
/// </remarks>
public sealed record RecordOwnershipRemovedEvent : DomainEvent<RecordOwnershipRemovedEvent>, IDomainEventDescriptor, IRelatedAggregateEvent
{
    public static ActivityCategory ActivityCategory => ActivityCategory.Removed;

    [JsonConstructor]
    public RecordOwnershipRemovedEvent(
        Guid id,
        string subjectType,
        string subjectAggregateType,
        Guid subjectId,
        IReadOnlyList<RecordOwnerPeriodValues> previousPeriods,
        EventActor actor,
        Instant timestamp)
        : base(actor, "1.0")
    {
        Id = id;
        SubjectType = subjectType;
        SubjectAggregateType = subjectAggregateType;
        SubjectId = subjectId;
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

    /// <summary>All the owner periods it had, in date order.</summary>
    public IReadOnlyList<RecordOwnerPeriodValues> PreviousPeriods { get; }

    [JsonIgnore]
    public string AggregateType => "RecordOwnership";

    [JsonIgnore]
    public Guid AggregateId => Id;

    /// <summary>The deleted record.</summary>
    [JsonIgnore]
    public IReadOnlyCollection<AggregateReference> RelatedAggregates => [new(SubjectAggregateType, SubjectId)];
}
