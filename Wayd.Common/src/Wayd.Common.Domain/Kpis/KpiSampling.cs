namespace Wayd.Common.Domain.Kpis;

/// <summary>
/// How a metric measured over a sample of items, such as cycle time, turns the items' values into one: which items it
/// keeps, and the statistic it takes of them.
/// </summary>
/// <param name="Statistic">The statistic taken of the kept items.</param>
/// <param name="Percentile">
/// The share of the items kept, 1 to 100; 100 keeps every item. Below 100, <paramref name="OutlierMethod"/> decides
/// which are left out.
/// </param>
/// <param name="OutlierMethod">Which items are left out when <paramref name="Percentile"/> is below 100.</param>
public sealed record KpiSampling(KpiSampleStatistic Statistic, int Percentile, KpiOutlierMethod OutlierMethod)
{
    /// <summary>The fewest percent of the items a sampling may keep.</summary>
    public const int MinPercentile = 1;

    /// <summary>Every item.</summary>
    public const int MaxPercentile = 100;

    /// <summary>The median of every item.</summary>
    public static KpiSampling MedianOfAll { get; } = new(KpiSampleStatistic.Median, MaxPercentile, KpiOutlierMethod.Balanced);

    /// <summary>The average of every item.</summary>
    public static KpiSampling AverageOfAll { get; } = new(KpiSampleStatistic.Average, MaxPercentile, KpiOutlierMethod.Balanced);

    /// <summary>
    /// What a KPI sourced before sampling could be chosen reads as: the median of every item, which is what every
    /// sampled metric computed then. Never the metric's current default, which may since have changed.
    /// </summary>
    public static KpiSampling Unchosen => MedianOfAll;

    /// <summary>Why this sampling cannot be used, or null when it can.</summary>
    public string? Validate()
    {
        if (!Enum.IsDefined(Statistic))
            return $"Unsupported statistic: {Statistic}.";
        if (!Enum.IsDefined(OutlierMethod))
            return $"Unsupported outlier method: {OutlierMethod}.";
        if (Percentile is < MinPercentile or > MaxPercentile)
            return KpiErrors.SamplingPercentileOutOfRange;

        return null;
    }
}
