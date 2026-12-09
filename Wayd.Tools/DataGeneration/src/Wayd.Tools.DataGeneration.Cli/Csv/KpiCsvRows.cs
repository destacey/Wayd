using CsvHelper;

namespace Wayd.Tools.DataGeneration.Cli.Csv;

// The KPI CSV rows, as the API import endpoint consumes them. Column names must match ImportKpiRequest,
// ImportKpiMeasurementRequest and ImportKpiCheckpointRequest in Wayd.Web.Api/Models/Kpis, and every column
// has to be present even when the seed leaves it empty: a missing header fails the whole file.

/// <summary>One row of the KPI file: a KPI on one record, named by subject type and id.</summary>
[CsvRecord]
public sealed partial class KpiCsvRow
{
    public required string ImportId { get; init; }
    public required string SubjectType { get; init; }
    public required Guid SubjectId { get; init; }
    public required string Name { get; init; }
    public string? Description { get; init; }
    public Guid? CategoryId { get; init; }
    public string? Prefix { get; init; }
    public string? Suffix { get; init; }
    public string? ExpressedAs { get; init; }
    public required string Direction { get; init; }
    public double? BaselineValue { get; init; }
    public DateOnly? BaselineWindowStart { get; init; }
    public DateOnly? BaselineWindowEnd { get; init; }
    public string? TargetKind { get; init; }
    public required double TargetValue { get; init; }
    public string? AtRiskKind { get; init; }
    public double? AtRiskValue { get; init; }
    public bool? IsClosed { get; init; }
    public string? WindowKind { get; init; }
    public DateOnly? WindowAnchorDate { get; init; }
    public int? WindowRollingCount { get; init; }
    public string? WindowRollingUnit { get; init; }
    public int? RollingAverageOf { get; init; }
    public string? MetricCode { get; init; }
    public string? SnapshotFrequency { get; init; }
    public string? SnapshotWeekday { get; init; }
}

/// <summary>
/// One row of the measurements file: one value of one KPI, named by the KPI row's ImportId, and saying when it was
/// taken the one way the KPI's window takes — a period, an as-of day, or a moment written with its offset.
/// </summary>
[CsvRecord]
public sealed partial class KpiMeasurementCsvRow
{
    public required string KpiImportId { get; init; }
    public DateOnly? PeriodStart { get; init; }
    public DateOnly? PeriodEnd { get; init; }
    public DateOnly? AsOf { get; init; }
    public string? MeasuredAt { get; init; }
    public required double Value { get; init; }
    public DateOnly? MeasuredOn { get; init; }
    public int? SampleSize { get; init; }
    public string? Note { get; init; }
}

/// <summary>One row of the checkpoints file: one checkpoint of one KPI's plan, named by the KPI row's ImportId.</summary>
[CsvRecord]
public sealed partial class KpiCheckpointCsvRow
{
    public required string KpiImportId { get; init; }
    public required DateOnly Date { get; init; }
    public required string Label { get; init; }
    public required double PlannedValue { get; init; }
    public double? AtRiskValue { get; init; }
}
