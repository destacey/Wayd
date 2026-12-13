using System.Text.Json.Serialization;
using NodaTime;
using Wayd.Common.Domain.Kpis;

namespace Wayd.Common.Domain.Events.Kpis;

/// <summary>
/// Where a KPI's measurements come from changed: from hand entry to a metric, back, or to another metric, schedule
/// or sampling. The measurements already recorded are kept.
/// </summary>
/// <remarks>Carries both ends, so the activity shows what the KPI was sourced from before.</remarks>
public sealed record KpiSourceChangedEvent : DomainEvent<KpiSourceChangedEvent>, IDomainEventDescriptor, IKpiEvent
{
    public static ActivityCategory ActivityCategory => ActivityCategory.Updated;

    [JsonConstructor]
    public KpiSourceChangedEvent(
        Guid id,
        int key,
        string subjectType,
        Guid subjectId,
        KpiSource source,
        KpiMetricSource? metric,
        KpiSource previousSource,
        KpiMetricSource? previousMetric,
        EventActor actor,
        Instant timestamp,
        IReadOnlyList<Guid>? finalizedMeasurementIds = null)
        : base(actor, "1.1")
    {
        Id = id;
        Key = key;
        SubjectType = subjectType;
        SubjectId = subjectId;
        Source = source;
        Metric = metric;
        PreviousSource = previousSource;
        PreviousMetric = previousMetric;
        FinalizedMeasurementIds = finalizedMeasurementIds ?? [];

        Timestamp = timestamp;
    }

    /// <summary>The KPI's id.</summary>
    public Guid Id { get; }

    /// <summary>The KPI's key.</summary>
    public int Key { get; }

    /// <inheritdoc/>
    public string SubjectType { get; }

    /// <inheritdoc/>
    public Guid SubjectId { get; }

    /// <summary>Where its measurements come from after the change.</summary>
    public KpiSource Source { get; }

    /// <summary>The metric, schedule and sampling after the change, or null when its values are entered by hand.</summary>
    public KpiMetricSource? Metric { get; }

    /// <summary>Where they came from before.</summary>
    public KpiSource PreviousSource { get; }

    /// <summary>The metric, schedule and sampling before, or null when they were entered by hand.</summary>
    public KpiMetricSource? PreviousMetric { get; }

    /// <summary>
    /// The provisional measurements made final as they stood, because the metric or sampling that computed them is no
    /// longer the source and so can never settle them.
    /// </summary>
    public IReadOnlyList<Guid> FinalizedMeasurementIds { get; }

    [JsonIgnore]
    public string AggregateType => "Kpi";

    [JsonIgnore]
    public Guid AggregateId => Id;

    [JsonIgnore]
    public IReadOnlyCollection<AggregateReference> RelatedAggregates => KpiEventRelations.For(SubjectType, SubjectId);
}
