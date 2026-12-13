namespace Wayd.Common.Domain.Kpis;

/// <summary>
/// The metric a KPI takes its values from, the days it is measured as of and, for a metric measured over a sample of
/// items, how it samples them.
/// </summary>
/// <param name="MetricCode">The registered metric's code.</param>
/// <param name="Schedule">The days a measurement is taken as of.</param>
/// <param name="Sampling">
/// How the metric samples its items; null for a metric that takes no sampling, or, when given to a KPI, for the
/// metric's default.
/// </param>
public sealed record KpiMetricSource(string MetricCode, KpiSnapshotSchedule Schedule, KpiSampling? Sampling = null)
{
    /// <summary>
    /// Why a KPI on <paramref name="subjectType"/> with <paramref name="window"/> cannot take its values from this
    /// source, or null when it can. On success, <paramref name="normalized"/> holds the source under the metric's
    /// registered code, with the metric's default sampling when it takes one and none was given, so a KPI is stored
    /// under one spelling and always says how it samples.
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

        if (Sampling is not null && !metric.Value.TakesSampling)
            return KpiErrors.MetricTakesNoSampling(metric.Value.Name);

        if (Sampling?.Validate() is { } samplingError)
            return samplingError;

        normalized = this with { MetricCode = metric.Value.Code, Sampling = Sampling ?? metric.Value.DefaultSampling };
        return null;
    }
}

/// <summary>
/// What a metric computed for one snapshot.
/// </summary>
/// <param name="Value">The raw value.</param>
/// <param name="SampleSize">How many items it was computed over, when the metric knows.</param>
public sealed record KpiComputedValue(double Value, int? SampleSize);
