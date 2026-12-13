using Wayd.Common.Application.Employees.Dtos;
using Wayd.Common.Domain.Enums;
using Wayd.Common.Domain.Kpis;

namespace Wayd.Common.Application.Kpis.Dtos;

/// <summary>
/// What a KPI is measured against, as entered and as it resolves today.
/// </summary>
/// <param name="Direction">Whether the KPI should go up or down.</param>
/// <param name="BaselineValue">Where it started, or null when it has not been measured yet.</param>
/// <param name="BaselineWindowStart">The first day the baseline was taken over, when known.</param>
/// <param name="BaselineWindowEnd">The last day the baseline was taken over, when known.</param>
/// <param name="TargetKind">How the target is stated.</param>
/// <param name="TargetValue">The value to reach, or the percentage change from the baseline.</param>
/// <param name="AtRiskKind">How the at-risk threshold is stated, or null when there is none.</param>
/// <param name="AtRiskValue">The threshold value, or the percentage of the way to the target.</param>
/// <param name="ResolvedTargetValue">The value the target comes to, or null when it is relative and there is no baseline.</param>
/// <param name="ResolvedAtRiskValue">The value the threshold comes to, or null when there is none.</param>
public sealed record KpiGoalDto(
    KpiTargetDirection Direction,
    double? BaselineValue,
    LocalDate? BaselineWindowStart,
    LocalDate? BaselineWindowEnd,
    KpiTargetKind TargetKind,
    double TargetValue,
    KpiAtRiskKind? AtRiskKind,
    double? AtRiskValue,
    double? ResolvedTargetValue,
    double? ResolvedAtRiskValue)
{
    /// <summary>The goal as the KPI holds it.</summary>
    public static KpiGoalDto From(KpiGoal goal) => new(
        goal.Direction,
        goal.Baseline.Value,
        goal.Baseline.Window?.Start,
        goal.Baseline.Window?.End,
        goal.Target.Kind,
        goal.Target.Value,
        goal.AtRisk?.Kind,
        goal.AtRisk?.Value,
        goal.TargetValue,
        goal.AtRiskValue);
}

/// <summary>
/// What a KPI's latest value means against its goal, worked out when read.
/// </summary>
/// <param name="Value">The latest raw value, or null when nothing has been measured.</param>
/// <param name="ChangeFromBaseline">The latest value less the baseline, or null without both.</param>
/// <param name="ChangeFromBaselinePercent">That change as a percentage of the baseline's magnitude; null without both or from a baseline of zero.</param>
/// <param name="ProgressToTarget">How far the value has moved from the baseline toward the target, where 1 is the target reached; null without a baseline.</param>
/// <param name="Health">Whether the value meets its checkpoint's planned value, or the target past the plan, is at risk, or neither; null when nothing has been measured.</param>
/// <param name="Trend">Whether the latest value moved the right way from the one before it.</param>
/// <param name="LatestValue">The latest raw measurement, which differs from <c>value</c> only when it is a rolling average.</param>
/// <param name="AveragedCount">How many measurements <c>value</c> averages, or null when it is the latest alone; fewer than the KPI asks for while it has fewer.</param>
/// <param name="Checkpoint">The checkpoint health was judged against, or null when it was judged against the target.</param>
public sealed record KpiReadingDto(
    double? Value,
    double? ChangeFromBaseline,
    double? ChangeFromBaselinePercent,
    double? ProgressToTarget,
    KpiHealth? Health,
    KpiTrend Trend,
    double? LatestValue,
    int? AveragedCount,
    KpiCheckpointDto? Checkpoint)
{
    /// <summary>The reading as worked out.</summary>
    public static KpiReadingDto From(KpiReading reading) => new(
        reading.Value,
        reading.ChangeFromBaseline,
        reading.ChangeFromBaselinePercent,
        reading.ProgressToTarget,
        reading.Health,
        reading.Trend,
        reading.LatestValue,
        reading.AveragedCount,
        reading.Checkpoint is { } checkpoint ? KpiCheckpointDto.From(checkpoint) : null);
}

/// <summary>One checkpoint of a KPI's plan.</summary>
/// <param name="Date">The day the planned value is due.</param>
/// <param name="Label">A short name for it, such as "Q1".</param>
/// <param name="PlannedValue">The value the KPI is expected to reach by then.</param>
/// <param name="AtRiskValue">The line short of the planned value past which a measurement is at risk, or null for two-state health.</param>
public sealed record KpiCheckpointDto(LocalDate Date, string Label, double PlannedValue, double? AtRiskValue)
{
    /// <summary>The checkpoint as the plan holds it.</summary>
    public static KpiCheckpointDto From(KpiCheckpointValues checkpoint) =>
        new(checkpoint.Date, checkpoint.Label, checkpoint.PlannedValue, checkpoint.AtRiskValue);
}

/// <summary>
/// One checkpoint of a KPI's plan with the latest measurement read against it: the last whose period ends after the
/// checkpoint before and on or before this one.
/// </summary>
/// <param name="Checkpoint">The checkpoint.</param>
/// <param name="Measurement">The measurement read against it, or null when none falls under it yet.</param>
/// <param name="Reading">What that measurement means against the checkpoint; with no measurement, no health and no trend.</param>
public sealed record KpiCheckpointReadingDto(KpiCheckpointDto Checkpoint, KpiPointDto? Measurement, KpiReadingDto Reading);

/// <summary>How a KPI's measurements are windowed.</summary>
/// <param name="Kind">How the window is formed.</param>
/// <param name="AnchorDate">The first day every measurement covers, for a cumulative KPI.</param>
/// <param name="RollingCount">How many units each measurement covers, for a rolling KPI.</param>
/// <param name="RollingUnit">What the rolling count counts, for a rolling KPI.</param>
public sealed record KpiMeasurementWindowDto(KpiWindowKind Kind, LocalDate? AnchorDate, int? RollingCount, KpiRollingUnit? RollingUnit)
{
    /// <summary>The window as the KPI holds it.</summary>
    public static KpiMeasurementWindowDto From(KpiMeasurementWindow window) =>
        new(window.Kind, window.AnchorDate, window.RollingCount, window.RollingUnit);
}

/// <summary>One value in a KPI's history, for a trend line.</summary>
/// <param name="PeriodStart">The first day the value describes.</param>
/// <param name="PeriodEnd">The last day the value describes.</param>
/// <param name="Value">The raw measured value.</param>
/// <param name="MeasuredAt">The moment a point-in-time value describes, or null for any other window.</param>
public sealed record KpiPointDto(LocalDate PeriodStart, LocalDate PeriodEnd, double Value, Instant? MeasuredAt = null);

/// <summary>The values of one KPI, oldest first, for drawing its history.</summary>
/// <param name="KpiId">The KPI's id.</param>
/// <param name="Values">Its measurements, oldest first.</param>
public sealed record KpiHistoryDto(Guid KpiId, IReadOnlyList<KpiPointDto> Values);

/// <summary>A KPI category as a KPI names it.</summary>
/// <param name="Id">The category's id.</param>
/// <param name="Name">What it is called.</param>
/// <param name="Order">Its position, lowest first, which a scorecard groups by.</param>
public sealed record KpiCategoryRefDto(Guid Id, string Name, int Order);

/// <summary>A KPI category as the settings list shows it.</summary>
/// <param name="Id">The category's id.</param>
/// <param name="Name">What it is called.</param>
/// <param name="Description">What kind of KPI belongs in it.</param>
/// <param name="Order">Its position, lowest first.</param>
/// <param name="IsActive">Whether it is offered for new KPIs.</param>
/// <param name="KpiCount">How many KPIs, open and closed, have it; one with any cannot be deleted.</param>
public sealed record KpiCategoryDto(Guid Id, string Name, string? Description, int Order, bool IsActive, int KpiCount);

/// <summary>
/// The metric a KPI's values are computed from and the days they are taken as of.
/// </summary>
/// <param name="MetricCode">The metric's code.</param>
/// <param name="MetricName">What the metric is called, or the code when no module registers it any more.</param>
/// <param name="Frequency">How often a value is taken.</param>
/// <param name="Weekday">The weekday a weekly value is taken as of; null for a monthly one.</param>
/// <param name="Sampling">How the metric samples its items; null for a metric that takes no sampling.</param>
public sealed record KpiMetricSourceDto(string MetricCode, string MetricName, KpiSnapshotFrequency Frequency, IsoDayOfWeek? Weekday, KpiSamplingDto? Sampling)
{
    /// <summary>The source, named from the registered metric.</summary>
    public static KpiMetricSourceDto From(KpiMetricSource source) => new(
        source.MetricCode,
        KpiMetrics.Resolve(source.MetricCode) is { IsSuccess: true } metric ? metric.Value.Name : source.MetricCode,
        source.Schedule.Frequency,
        source.Schedule.Weekday,
        KpiSamplingDto.FromOrNull(source.Sampling));
}

/// <summary>How a metric measured over a sample of items turns their values into one.</summary>
/// <param name="Statistic">The statistic taken of the kept items.</param>
/// <param name="Percentile">The share of the items kept, 1 to 100.</param>
/// <param name="OutlierMethod">Which items are left out when <paramref name="Percentile"/> is below 100.</param>
public sealed record KpiSamplingDto(KpiSampleStatistic Statistic, int Percentile, KpiOutlierMethod OutlierMethod)
{
    /// <summary>The sampling as given, or null for none.</summary>
    public static KpiSamplingDto? FromOrNull(KpiSampling? sampling) =>
        sampling is null ? null : new(sampling.Statistic, sampling.Percentile, sampling.OutlierMethod);
}

/// <summary>
/// One KPI as a scorecard lists it: what it is, its goal, its latest reading and its recent values.
/// </summary>
public sealed record KpiSummaryDto
{
    /// <summary>The KPI's id.</summary>
    public required Guid Id { get; init; }

    /// <summary>The KPI's unique number, an alternate key to its id.</summary>
    public required int Key { get; init; }

    /// <summary>What it is called.</summary>
    public required string Name { get; init; }

    /// <summary>What it measures and why.</summary>
    public string? Description { get; init; }

    /// <summary>The category it is grouped under, or null when uncategorized.</summary>
    public KpiCategoryRefDto? Category { get; init; }

    /// <summary>A symbol shown before a value.</summary>
    public string? Prefix { get; init; }

    /// <summary>A unit shown after a value.</summary>
    public string? Suffix { get; init; }

    /// <summary>Where its measurements come from.</summary>
    public required KpiSource Source { get; init; }

    /// <summary>The metric its values are computed from, or null when they are entered by hand.</summary>
    public KpiMetricSourceDto? Metric { get; init; }

    /// <summary>Which reading the scorecard shows.</summary>
    public required KpiExpressedAs ExpressedAs { get; init; }

    /// <summary>How its measurements are windowed: which span of time each value describes.</summary>
    public required KpiMeasurementWindowDto Window { get; init; }

    /// <summary>How many of the latest measurements the reading averages, or null when it reads the latest alone.</summary>
    public int? RollingAverageOf { get; init; }

    /// <summary>Whether it is on the scorecard.</summary>
    public required KpiStatus Status { get; init; }

    /// <summary>Its position on the scorecard, lowest first.</summary>
    public required int Order { get; init; }

    /// <summary>What it is measured against.</summary>
    public required KpiGoalDto Goal { get; init; }

    /// <summary>What its latest value means against the goal, or against the checkpoint it falls under.</summary>
    public required KpiReadingDto Reading { get; init; }

    /// <summary>Its checkpoint plan, in date order; empty when it has none.</summary>
    public required IReadOnlyList<KpiCheckpointDto> Checkpoints { get; init; }

    /// <summary>Its most recent values, oldest first, for a trend line.</summary>
    public required IReadOnlyList<KpiPointDto> RecentValues { get; init; }
}

/// <summary>
/// Every active KPI on one record, and what the caller may do with them.
/// </summary>
public sealed record KpiScorecardDto
{
    /// <summary>The record's registered subject type.</summary>
    public required string SubjectType { get; init; }

    /// <summary>The record's id.</summary>
    public required Guid SubjectId { get; init; }

    /// <summary>The record's name.</summary>
    public required string SubjectName { get; init; }

    /// <summary>The record's short code, when it has one.</summary>
    public string? SubjectCode { get; init; }

    /// <summary>Whether the caller may add, change and remove the record's KPIs and their measurements.</summary>
    public required bool CanManage { get; init; }

    /// <summary>The active KPIs, by category order (uncategorized last), then position, then key.</summary>
    public required IReadOnlyList<KpiSummaryDto> Kpis { get; init; }
}

/// <summary>One measurement as a KPI's history lists it.</summary>
public sealed record KpiMeasurementDto
{
    /// <summary>The measurement's id.</summary>
    public required Guid Id { get; init; }

    /// <summary>The raw measured value.</summary>
    public required double Value { get; init; }

    /// <summary>The first day the value describes.</summary>
    public required LocalDate PeriodStart { get; init; }

    /// <summary>The last day the value describes: for a cumulative or rolling KPI, the day it was taken as of.</summary>
    public required LocalDate PeriodEnd { get; init; }

    /// <summary>The kind of record the period covers, if any.</summary>
    public KpiPeriodRecordKind? PeriodRecordKind { get; init; }

    /// <summary>The sprint, planning interval or release the period covers, if any.</summary>
    public Guid? PeriodRecordId { get; init; }

    /// <summary>The moment a point-in-time value describes, or null for any other window.</summary>
    public Instant? MeasuredAt { get; init; }

    /// <summary>The day the value was taken.</summary>
    public required LocalDate MeasuredOn { get; init; }

    /// <summary>The employee who took it, when known.</summary>
    public EmployeeNavigationDto? MeasuredBy { get; init; }

    /// <summary>How the value was arrived at.</summary>
    public required KpiMeasurementSource Source { get; init; }

    /// <summary>How many items the value was computed over, when known.</summary>
    public int? SampleSize { get; init; }

    /// <summary>Context the person recording it added.</summary>
    public string? Note { get; init; }

    /// <summary>Whether a computed value may still change on its own; null for one entered by hand.</summary>
    public KpiMeasurementState? State { get; init; }

    /// <summary>What Wayd last computed for the period; differs from the value when a person corrected it.</summary>
    public double? ComputedValue { get; init; }

    /// <summary>When Wayd last computed it.</summary>
    public Instant? ComputedAt { get; init; }

    /// <summary>
    /// When Wayd last wrote the data the computed value is worked out from, such as a synced work item; null for a
    /// value entered by hand, or when the metric cannot tell.
    /// </summary>
    public Instant? DataChangedAt { get; init; }

    /// <summary>
    /// Whether that data changed after Wayd computed the value, so recalculating it may give a different value. Never
    /// true for a corrected value, which recalculation leaves alone.
    /// </summary>
    public bool PossiblyStale { get; init; }

    /// <summary>The measurement, naming whoever took it from those given.</summary>
    public static KpiMeasurementDto From(KpiMeasurement measurement, IReadOnlyDictionary<Guid, EmployeeNavigationDto> employees) => new()
    {
        Id = measurement.Id,
        Value = measurement.Value,
        PeriodStart = measurement.PeriodStart,
        PeriodEnd = measurement.PeriodEnd,
        PeriodRecordKind = measurement.PeriodRecordKind,
        PeriodRecordId = measurement.PeriodRecordId,
        MeasuredAt = measurement.MeasuredAt,
        MeasuredOn = measurement.MeasuredOn,
        MeasuredBy = measurement.MeasuredById is { } id ? employees.GetValueOrDefault(id) : null,
        Source = measurement.Source,
        SampleSize = measurement.SampleSize,
        Note = measurement.Note,
        State = measurement.State,
        ComputedValue = measurement.ComputedValue,
        ComputedAt = measurement.ComputedAt,
    };
}

/// <summary>
/// One KPI with every measurement taken, newest first, and what the caller may do with it.
/// </summary>
public sealed record KpiDetailsDto
{
    /// <summary>The KPI as a scorecard lists it.</summary>
    public required KpiSummaryDto Kpi { get; init; }

    /// <summary>The record's name.</summary>
    public required string SubjectName { get; init; }

    /// <summary>Whether the caller may change the KPI and its measurements.</summary>
    public required bool CanManage { get; init; }

    /// <summary>Every measurement, newest period first, then newest moment.</summary>
    public required IReadOnlyList<KpiMeasurementDto> Measurements { get; init; }

    /// <summary>Each checkpoint of its plan in date order, with the measurement read against it; empty without a plan.</summary>
    public required IReadOnlyList<KpiCheckpointReadingDto> CheckpointReadings { get; init; }
}
