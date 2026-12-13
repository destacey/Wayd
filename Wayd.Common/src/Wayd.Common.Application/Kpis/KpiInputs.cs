using Wayd.Common.Domain.Enums;
using Wayd.Common.Domain.Kpis;

namespace Wayd.Common.Application.Kpis;

/// <summary>
/// A KPI's baseline as a caller supplies it: a value and, optionally, the days it was taken over.
/// </summary>
/// <param name="Value">The baseline value, or null when the KPI has not been measured yet.</param>
/// <param name="WindowStart">The first day the baseline was taken over. Given with <c>windowEnd</c> or not at all.</param>
/// <param name="WindowEnd">The last day the baseline was taken over.</param>
public sealed record KpiBaselineInput(double? Value, LocalDate? WindowStart, LocalDate? WindowEnd)
{
    /// <summary>The baseline, failing when only one end of the window is given or it ends before it starts.</summary>
    public Result<KpiBaseline> ToBaseline()
    {
        if (WindowStart.HasValue != WindowEnd.HasValue)
            return Result.Failure<KpiBaseline>("A baseline window needs both a start and an end.");

        if (WindowStart is not { } start || WindowEnd is not { } end)
            return new KpiBaseline(Value, null);

        return KpiPeriod.Create(start, end).Map(window => new KpiBaseline(Value, window));
    }
}

/// <summary>
/// What a KPI aims for as a caller supplies it: its direction, its target and an optional at-risk threshold.
/// </summary>
/// <param name="Direction">Whether the KPI should go up or down.</param>
/// <param name="TargetKind">How the target is stated.</param>
/// <param name="TargetValue">The value to reach, or the percentage change from the baseline.</param>
/// <param name="AtRiskKind">How the at-risk threshold is stated, or null for none.</param>
/// <param name="AtRiskValue">The threshold value, or the percentage of the way to the target. Required with <c>atRiskKind</c>.</param>
public sealed record KpiTargetInput(
    KpiTargetDirection Direction,
    KpiTargetKind TargetKind,
    double TargetValue,
    KpiAtRiskKind? AtRiskKind,
    double? AtRiskValue)
{
    /// <summary>The target as entered.</summary>
    public KpiTarget ToTarget() => new(TargetKind, TargetValue);

    /// <summary>The at-risk threshold, failing when a kind is given without a value or a value without a kind.</summary>
    public Result<KpiAtRiskThreshold?> ToAtRisk()
    {
        if (AtRiskKind.HasValue != AtRiskValue.HasValue)
            return Result.Failure<KpiAtRiskThreshold?>("An at-risk threshold needs both how it is stated and its value.");

        return AtRiskKind is { } kind ? new KpiAtRiskThreshold(kind, AtRiskValue!.Value) : (KpiAtRiskThreshold?)null;
    }
}

/// <summary>
/// How a KPI's measurements are windowed, as a caller supplies it.
/// </summary>
/// <param name="Kind">How the window is formed.</param>
/// <param name="AnchorDate">The first day every measurement covers, for a cumulative KPI.</param>
/// <param name="RollingCount">How many units each measurement covers, for a rolling KPI.</param>
/// <param name="RollingUnit">What the rolling count counts, for a rolling KPI.</param>
public sealed record KpiWindowInput(KpiWindowKind Kind, LocalDate? AnchorDate, int? RollingCount, KpiRollingUnit? RollingUnit)
{
    /// <summary>The window as the domain holds it; the domain checks it holds together.</summary>
    public KpiMeasurementWindow ToWindow() => new(Kind, AnchorDate, RollingCount, RollingUnit);
}

/// <summary>
/// The metric a KPI's values are computed from, how often, and how it samples its items, as a caller supplies it.
/// </summary>
/// <param name="MetricCode">The registered metric's code.</param>
/// <param name="Frequency">How often a value is taken.</param>
/// <param name="Weekday">The weekday a weekly value is taken as of; Sunday when a weekly schedule names none.</param>
/// <param name="Sampling">How the metric samples its items; null for the metric's default, or a metric that takes none.</param>
public sealed record KpiMetricSourceInput(string MetricCode, KpiSnapshotFrequency Frequency, IsoDayOfWeek? Weekday, KpiSampling? Sampling = null)
{
    /// <summary>The source as the domain holds it; the domain checks the metric, schedule and sampling fit the KPI.</summary>
    public KpiMetricSource ToSource() => new(
        MetricCode,
        new KpiSnapshotSchedule(Frequency, Frequency == KpiSnapshotFrequency.Weekly ? Weekday ?? KpiSnapshotSchedule.DefaultWeekday : Weekday),
        Sampling);
}

/// <summary>
/// A measurement as a caller supplies it. When it was taken is given one way, as the KPI's window takes it: a period
/// for a per-period KPI, an as-of day for a cumulative or rolling one, a moment for a point-in-time one.
/// </summary>
/// <param name="Value">The raw measured value.</param>
/// <param name="PeriodStart">The first day the value describes, for a per-period KPI.</param>
/// <param name="PeriodEnd">The last day the value describes, for a per-period KPI.</param>
/// <param name="PeriodRecordKind">The kind of record the period covers, if any.</param>
/// <param name="PeriodRecordId">The sprint, planning interval or release the period covers, if any.</param>
/// <param name="MeasuredOn">The day the value was taken; when not given, the last day the value covers.</param>
/// <param name="SampleSize">How many items the value was computed over, when known.</param>
/// <param name="Note">Context for the value.</param>
/// <param name="AsOf">The last day the value covers, for a cumulative or rolling KPI.</param>
/// <param name="MeasuredAt">The moment the value describes, for a point-in-time KPI.</param>
public sealed record KpiMeasurementValuesInput(
    double Value,
    LocalDate? PeriodStart,
    LocalDate? PeriodEnd,
    KpiPeriodRecordKind? PeriodRecordKind,
    Guid? PeriodRecordId,
    LocalDate? MeasuredOn,
    int? SampleSize,
    string? Note,
    LocalDate? AsOf = null,
    Instant? MeasuredAt = null)
{
    /// <summary>
    /// The domain's input, recorded by hand by the given employee, failing when a period is half given or ends before
    /// it starts. Whether the way it was given fits the KPI is the KPI's to decide.
    /// </summary>
    /// <param name="measuredById">Who took the value, when known.</param>
    /// <param name="zone">The system time zone, which a moment's day is read in when the day it was taken is not given.</param>
    public Result<KpiMeasurementInput> ToInput(Guid? measuredById, DateTimeZone zone)
    {
        if (PeriodStart.HasValue != PeriodEnd.HasValue)
            return Result.Failure<KpiMeasurementInput>("A period needs both its first and its last day.");

        KpiPeriod? period = null;
        if (PeriodStart is { } start && PeriodEnd is { } end)
        {
            var created = KpiPeriod.Create(start, end);
            if (created.IsFailure)
                return Result.Failure<KpiMeasurementInput>(created.Error);
            period = created.Value;
        }

        var lastDay = PeriodEnd ?? AsOf ?? MeasuredAt?.InZone(zone).Date;
        if ((MeasuredOn ?? lastDay) is not { } measuredOn)
            return Result.Failure<KpiMeasurementInput>(KpiErrors.PeriodRequired);

        return new KpiMeasurementInput(
            Value, new KpiMeasurementTime(period, AsOf, MeasuredAt), PeriodRecordKind, PeriodRecordId, measuredOn, measuredById,
            KpiMeasurementSource.Manual, SampleSize, Note);
    }
}
