using System.Text.Json.Serialization;
using NodaTime;
using Wayd.Common.Domain.Metrics;

namespace Wayd.Common.Domain.Events.Metrics;

/// <summary>
/// A record dropped its saved metric set and returned to its default set, which it follows from then on.
/// </summary>
/// <remarks>
/// Also listed on the record's own Activity, such as a team's, so the people who read its metrics see the change there.
/// </remarks>
public sealed record MetricSetResetEvent : DomainEvent<MetricSetResetEvent>, IDomainEventDescriptor, IRelatedAggregateEvent
{
    public static ActivityCategory ActivityCategory => ActivityCategory.Removed;

    public MetricSetResetEvent(
        Guid id,
        string subjectType,
        string subjectAggregateType,
        Guid subjectId,
        IReadOnlyList<MetricChoice> fromMetrics,
        IReadOnlyList<MetricChoice> toMetrics,
        EventActor actor,
        Instant timestamp)
        : base(actor, "1.0")
    {
        Id = id;
        SubjectType = subjectType;
        SubjectAggregateType = subjectAggregateType;
        SubjectId = subjectId;
        FromMetrics = fromMetrics;
        ToMetrics = toMetrics;

        Timestamp = timestamp;
    }

    /// <summary>The metric set's id.</summary>
    public Guid Id { get; }

    /// <summary>The registered subject type of the record, such as <c>organization.team</c>.</summary>
    public string SubjectType { get; }

    /// <summary>The aggregate type the record's own activity is filed under, such as <c>Team</c>.</summary>
    public string SubjectAggregateType { get; }

    /// <summary>The record's id.</summary>
    public Guid SubjectId { get; }

    /// <summary>The saved metrics it dropped, in order, with their settings.</summary>
    public IReadOnlyList<MetricChoice> FromMetrics { get; }

    /// <summary>The default set it shows from then on, in order, as it was worked out at the time.</summary>
    public IReadOnlyList<MetricChoice> ToMetrics { get; }

    [JsonIgnore]
    public string AggregateType => "MetricSet";

    [JsonIgnore]
    public Guid AggregateId => Id;

    [JsonIgnore]
    public IReadOnlyCollection<AggregateReference> RelatedAggregates => [new(SubjectAggregateType, SubjectId)];
}
