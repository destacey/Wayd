using System.Text.Json.Serialization;
using NodaTime;

namespace Wayd.Common.Domain.Events.BusinessOrganizations;

/// <summary>
/// One of a record's owner periods had been recorded wrongly and was rewritten: its business organization, the day it
/// starts, or both.
/// </summary>
/// <remarks>
/// Listed on the record's own Activity and not on either organization's, which people who cannot see the record read.
/// </remarks>
public sealed record RecordOwnerPeriodCorrectedEvent : DomainEvent<RecordOwnerPeriodCorrectedEvent>, IDomainEventDescriptor, IRelatedAggregateEvent
{
    public static ActivityCategory ActivityCategory => ActivityCategory.Updated;

    [JsonConstructor]
    public RecordOwnerPeriodCorrectedEvent(
        Guid id,
        string subjectType,
        string subjectAggregateType,
        Guid subjectId,
        Guid periodId,
        Guid fromOrganizationId,
        Guid toOrganizationId,
        LocalDate fromStart,
        LocalDate toStart,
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
        PeriodId = periodId;
        FromOrganizationId = fromOrganizationId;
        ToOrganizationId = toOrganizationId;
        FromStart = fromStart;
        ToStart = toStart;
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

    /// <summary>The period corrected. It is no longer among <see cref="Periods"/> when it became part of the one before.</summary>
    public Guid PeriodId { get; }

    /// <summary>The owner recorded by mistake, or the same as <see cref="ToOrganizationId"/> when only the start was wrong.</summary>
    public Guid FromOrganizationId { get; }

    /// <summary>The owner the period should have had.</summary>
    public Guid ToOrganizationId { get; }

    /// <summary>The start recorded by mistake, or the same as <see cref="ToStart"/> when only the owner was wrong.</summary>
    public LocalDate FromStart { get; }

    /// <summary>The day the period should have started.</summary>
    public LocalDate ToStart { get; }

    /// <summary>All the record's owner periods after the correction, in date order.</summary>
    public IReadOnlyList<RecordOwnerPeriodValues> Periods { get; }

    /// <summary>All the record's owner periods before the correction, in date order.</summary>
    public IReadOnlyList<RecordOwnerPeriodValues> PreviousPeriods { get; }

    [JsonIgnore]
    public string AggregateType => "RecordOwnership";

    [JsonIgnore]
    public Guid AggregateId => Id;

    /// <summary>The record, whose activity shows the correction.</summary>
    [JsonIgnore]
    public IReadOnlyCollection<AggregateReference> RelatedAggregates => [new(SubjectAggregateType, SubjectId)];
}
