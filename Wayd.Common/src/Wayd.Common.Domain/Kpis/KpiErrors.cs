namespace Wayd.Common.Domain.Kpis;

/// <summary>
/// The failures KPIs report, shared by the domain, the handlers and their tests.
/// </summary>
public static class KpiErrors
{
    /// <summary>No subject type was given.</summary>
    public const string SubjectTypeRequired = "A KPI subject type is required.";

    /// <summary>A subject type no module registered.</summary>
    public static string UnknownSubjectType(string key) => $"'{key}' is not a kind of record that can carry KPIs.";

    /// <summary>A number that is NaN or infinite.</summary>
    public static string NotAFiniteNumber(string field) => $"The {field} must be a finite number.";

    /// <summary>A period that ends before it starts.</summary>
    public const string PeriodEndsBeforeStart = "A period must end on or after the day it starts.";

    /// <summary>A baseline window given without a baseline value.</summary>
    public const string BaselineWindowWithoutValue = "A baseline window needs a baseline value.";

    /// <summary>A relative target, or an at-risk threshold stated as progress, on a KPI with no baseline.</summary>
    public const string BaselineRequired = "A target or at-risk threshold stated relative to the baseline needs a baseline value.";

    /// <summary>A relative target from a baseline of zero, which resolves to the baseline itself.</summary>
    public const string RelativeChangeFromZero = "A percentage change from a baseline of zero is always zero. State the target as a value instead.";

    /// <summary>A relative target with no positive change.</summary>
    public const string RelativeChangeMustBePositive = "A percentage change must be greater than zero; the KPI's direction says which way it goes.";

    /// <summary>A baseline that already meets the target.</summary>
    public const string BaselineMeetsTargetIncrease = "The baseline must be below the target when the KPI should increase.";

    /// <summary>A baseline that already meets the target.</summary>
    public const string BaselineMeetsTargetDecrease = "The baseline must be above the target when the KPI should decrease.";

    /// <summary>An at-risk threshold stated as progress outside 0–100.</summary>
    public const string AtRiskProgressOutOfRange = "An at-risk threshold stated as progress must be between 0 and 100 percent, exclusive.";

    /// <summary>An at-risk threshold that is not short of the target.</summary>
    public const string AtRiskNotShortOfTargetIncrease = "The at-risk threshold must be below the target when the KPI should increase.";

    /// <summary>An at-risk threshold that is not short of the target.</summary>
    public const string AtRiskNotShortOfTargetDecrease = "The at-risk threshold must be above the target when the KPI should decrease.";

    /// <summary>Changing the measurements of a closed KPI.</summary>
    public const string KpiClosed = "This KPI is closed. Reopen it to change its measurements.";

    /// <summary>Closing a KPI that is already closed.</summary>
    public const string AlreadyClosed = "This KPI is already closed.";

    /// <summary>Reopening a KPI that is not closed.</summary>
    public const string NotClosed = "This KPI is not closed.";

    /// <summary>A measurement period that overlaps another on the same KPI.</summary>
    public const string PeriodOverlaps = "This period overlaps another measurement on the KPI. Each period can hold one measurement.";

    /// <summary>A measurement id that is not on the KPI.</summary>
    public const string MeasurementNotFound = "The measurement was not found on this KPI.";

    /// <summary>A negative sample size.</summary>
    public const string SampleSizeNegative = "A sample size cannot be negative.";

    /// <summary>A covered record given only by kind or only by id.</summary>
    public const string PeriodRecordIncomplete = "A period that covers a sprint, planning interval or release needs both the kind and the id.";

    /// <summary>A cumulative window with no anchor date.</summary>
    public const string CumulativeAnchorRequired = "A cumulative KPI needs the anchor date its measurements count from.";

    /// <summary>An anchor date on a window that is not cumulative.</summary>
    public const string AnchorOnlyForCumulative = "Only a cumulative KPI has an anchor date.";

    /// <summary>A rolling window without both its count and its unit.</summary>
    public const string RollingLengthRequired = "A rolling KPI needs how many units its window covers and what the units are.";

    /// <summary>A rolling window of no units, or of more days than any KPI needs.</summary>
    public static readonly string RollingCountOutOfRange = $"A rolling window must cover at least one unit and at most {KpiMeasurementWindow.MaxRollingDays} days.";

    /// <summary>A rolling length on a window that is not rolling.</summary>
    public const string RollingLengthOnlyForRolling = "Only a rolling KPI has a rolling window length.";

    /// <summary>Changing the window of a KPI that already has measurements.</summary>
    public const string WindowLockedByMeasurements = "A KPI's measurement window cannot change once it has measurements, since they were recorded under the old one. Close it and add a new KPI instead.";

    /// <summary>A per-period KPI's measurement given without a period.</summary>
    public const string PeriodRequired = "This KPI is measured per period: give the period's first and last day, and not an as-of date or a moment.";

    /// <summary>A cumulative or rolling KPI's measurement given without an as-of date.</summary>
    public const string AsOfDateRequired = "This KPI's period is worked out from the day a value is taken: give an as-of date, and not a period or a moment.";

    /// <summary>A point-in-time KPI's measurement given without its moment.</summary>
    public const string MomentRequired = "This KPI is measured at a point in time: give the moment the value describes, and not a period or an as-of date.";

    /// <summary>A cumulative KPI's measurement taken before its anchor date.</summary>
    public const string AsOfBeforeAnchor = "A cumulative KPI's measurement cannot be taken before its anchor date.";

    /// <summary>A second cumulative or rolling measurement as of the same day.</summary>
    public const string AsOfTaken = "This KPI already has a measurement as of that day.";

    /// <summary>A second point-in-time measurement at the same moment.</summary>
    public const string MomentTaken = "This KPI already has a measurement at that moment.";

    /// <summary>A covered record named on a KPI whose window does not take one.</summary>
    public const string PeriodRecordOnlyPerPeriod = "Only a per-period KPI's measurement can name the sprint, planning interval or release it covers.";

    /// <summary>A rolling average outside the allowed count.</summary>
    public static readonly string RollingAverageOutOfRange = $"A rolling average must be over {Kpi.MinRollingAverageOf} to {Kpi.MaxRollingAverageOf} measurements.";

    /// <summary>A rolling average on a KPI that is not measured per period.</summary>
    public const string RollingAverageOnlyPerPeriod = "Only a per-period KPI can be read as a rolling average: other windows already cover a span of their own.";

    /// <summary>Changing the checkpoint plan of a closed KPI.</summary>
    public const string PlanLockedClosed = "This KPI is closed. Reopen it to change its checkpoint plan.";

    /// <summary>A plan with more checkpoints than a KPI holds.</summary>
    public static readonly string TooManyCheckpoints = $"A checkpoint plan can hold at most {KpiCheckpointPlan.MaxCheckpoints} checkpoints.";

    /// <summary>A plan with an empty entry.</summary>
    public const string CheckpointRequired = "Every checkpoint in a plan needs a date, label and planned value.";

    /// <summary>Two checkpoints on one day.</summary>
    public const string CheckpointDateTaken = "Each checkpoint in a plan needs its own date.";

    /// <summary>A checkpoint without a label.</summary>
    public const string CheckpointLabelRequired = "A checkpoint needs a label, such as \"Q1\".";

    /// <summary>A checkpoint label past the length a checkpoint holds.</summary>
    public static readonly string CheckpointLabelTooLong = $"A checkpoint label can be at most {KpiCheckpointPlan.LabelMaxLength} characters.";

    /// <summary>A checkpoint at-risk value that is not short of its planned value.</summary>
    public const string CheckpointAtRiskNotShortIncrease = "A checkpoint's at-risk value must be below its planned value when the KPI should increase.";

    /// <summary>A checkpoint at-risk value that is not short of its planned value.</summary>
    public const string CheckpointAtRiskNotShortDecrease = "A checkpoint's at-risk value must be above its planned value when the KPI should decrease.";

    /// <summary>A direction change that would leave a checkpoint's at-risk value on the wrong side of its planned value.</summary>
    public const string DirectionConflictsWithPlan = "The checkpoint plan's at-risk values sit on the side of the old direction. Remove them from the plan, change the direction, then add them back on the new side.";

    /// <summary>A reorder whose list is not exactly the subject's KPIs.</summary>
    public const string ReorderMismatch = "The new order must list every KPI on the subject exactly once.";

    /// <summary>No metric code was given.</summary>
    public const string MetricRequired = "A metric is required.";

    /// <summary>A metric code no module registered.</summary>
    public static string UnknownMetric(string code) => $"'{code}' is not a metric Wayd can compute.";

    /// <summary>A metric that records' pages show but that is not computed as a KPI.</summary>
    public static string MetricNotComputableAsKpi(string metricName) => $"{metricName} is shown on records' pages but cannot be computed as a KPI.";

    /// <summary>A metric that cannot measure the KPI's kind of record.</summary>
    public static string MetricNotForSubjectType(string metricName) => $"{metricName} cannot be measured on this kind of record.";

    /// <summary>A metric that cannot be measured over the KPI's window.</summary>
    public static string MetricWindowNotSupported(string metricName) => $"{metricName} cannot be measured over this KPI's window. Change the window first, or choose another metric.";

    /// <summary>A sampling given for a metric that measures no sample of items.</summary>
    public static string MetricTakesNoSampling(string metricName) => $"{metricName} is not measured over a sample of items, so it takes no statistic, percentile or outlier method.";

    /// <summary>A sampling percentile outside 1 to 100.</summary>
    public static readonly string SamplingPercentileOutOfRange = $"The percentile must be from {KpiSampling.MinPercentile} to {KpiSampling.MaxPercentile}.";

    /// <summary>A metric source given without a schedule.</summary>
    public const string SnapshotScheduleRequired = "A metric-sourced KPI needs a snapshot schedule.";

    /// <summary>A weekly schedule with no weekday.</summary>
    public const string SnapshotWeekdayRequired = "A weekly snapshot schedule needs the weekday it is taken as of.";

    /// <summary>A weekday on a schedule that is not weekly.</summary>
    public const string SnapshotWeekdayOnlyWeekly = "Only a weekly snapshot schedule takes a weekday.";

    /// <summary>A computed measurement recorded on a KPI that takes its values by hand.</summary>
    public const string NotMetricSourced = "This KPI's values are entered by hand, not computed from a metric.";

    /// <summary>A measurement recorded by hand that claims to have been computed.</summary>
    public const string EnteredMeasurementMustBeManual = "A measurement entered by hand must have the Manual source; only Wayd records computed values.";

    /// <summary>A computed measurement changed as if it were entered by hand.</summary>
    public const string ComputedMeasurementChange = "Wayd computed this measurement. Correct its value instead of changing it.";

    /// <summary>A correction, reset or recalculation of a value entered by hand.</summary>
    public const string MeasurementNotComputed = "This measurement was entered by hand, so it has no computed value.";

    /// <summary>A reset of a computed value that was never corrected.</summary>
    public const string MeasurementNotCorrected = "This measurement has not been corrected.";

    /// <summary>A recalculation asked of a value a person corrected.</summary>
    public const string MeasurementCorrected = "This measurement was corrected by hand. Reset it to its computed value before recalculating it.";

    /// <summary>A recalculation that would replace a final value, asked without confirming it.</summary>
    public const string FinalRecalculationUnconfirmed = "This measurement is final. Confirm the recalculation to replace it.";
}
