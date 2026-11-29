using System.Text.Json.Serialization;
using NodaTime;

namespace Wayd.Common.Domain.Events.Kpis;

/// <summary>
/// Wayd computed a measurement's value again: when its settle period passed, or when someone asked. When the metric
/// had no value any more, the measurement was removed and <see cref="Measurement"/> is null.
/// </summary>
/// <remarks>Carries both values, so the activity shows what a recalculation replaced.</remarks>
public sealed record KpiMeasurementRecalculatedEvent : DomainEvent<KpiMeasurementRecalculatedEvent>, IDomainEventDescriptor, IKpiEvent
{
    public static ActivityCategory ActivityCategory => ActivityCategory.Updated;

    [JsonConstructor]
    public KpiMeasurementRecalculatedEvent(
        Guid id,
        int key,
        string subjectType,
        Guid subjectId,
        KpiMeasurementValues? measurement,
        KpiMeasurementValues previous,
        EventActor actor,
        Instant timestamp)
        : base(actor, "1.0")
    {
        Id = id;
        Key = key;
        SubjectType = subjectType;
        SubjectId = subjectId;
        Measurement = measurement;
        Previous = previous;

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

    /// <summary>The measurement as recalculated, or null when it was removed because the metric had no value.</summary>
    public KpiMeasurementValues? Measurement { get; }

    /// <summary>The measurement before.</summary>
    public KpiMeasurementValues Previous { get; }

    [JsonIgnore]
    public string AggregateType => "Kpi";

    [JsonIgnore]
    public Guid AggregateId => Id;

    [JsonIgnore]
    public IReadOnlyCollection<AggregateReference> RelatedAggregates => KpiEventRelations.For(SubjectType, SubjectId);
}
