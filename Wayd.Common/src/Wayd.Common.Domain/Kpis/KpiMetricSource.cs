namespace Wayd.Common.Domain.Kpis;

/// <summary>
/// The metric a KPI takes its values from and the days it is measured as of.
/// </summary>
/// <param name="MetricCode">The registered metric's code.</param>
/// <param name="Schedule">The days a measurement is taken as of.</param>
public sealed record KpiMetricSource(string MetricCode, KpiSnapshotSchedule Schedule)
{
    /// <summary>
    /// Why a KPI on <paramref name="subjectType"/> with <paramref name="window"/> cannot take its values from this
    /// source, or null when it can. On success, <paramref name="normalized"/> holds the source under the metric's
    /// registered code, so a KPI is stored under one spelling.
    /// </summary>
    public string? Validate(string subjectType, KpiMeasurementWindow window, out KpiMetricSource normalized)
    {
        normalized = this;

        if (Schedule is null)
            return KpiErrors.SnapshotScheduleRequired;

        var scheduleError = Schedule.Validate();
        if (scheduleError is not null)
            return scheduleError;

        var metric = KpiMetrics.Resolve(MetricCode);
        if (metric.IsFailure)
            return metric.Error;

        if (!metric.Value.AppliesTo(subjectType))
            return KpiErrors.MetricNotForSubjectType(metric.Value.Name);

        if (!metric.Value.Supports(window))
            return KpiErrors.MetricWindowNotSupported(metric.Value.Name);

        normalized = this with { MetricCode = metric.Value.Code };
        return null;
    }
}

/// <summary>
/// What a metric computed for one snapshot.
/// </summary>
/// <param name="Value">The raw value.</param>
/// <param name="SampleSize">How many items it was computed over, when the metric knows.</param>
public sealed record KpiComputedValue(double Value, int? SampleSize);
