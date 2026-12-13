using NodaTime;
using Wayd.Common.Domain.Kpis;

namespace Wayd.Work.Domain.Models.Flow;

/// <summary>
/// The one rule for a work item's cycle time, and the statistics drawn from a set of them. Every report, KPI and
/// assessment that measures cycle time goes through here, so they agree on which items count.
/// </summary>
public static class CycleTimes
{
    /// <summary>
    /// Days from <paramref name="activated"/> to <paramref name="done"/>; null when either is missing or the item
    /// was done no later than it was activated. An item that skipped Active is stamped activated when done, so it
    /// has no cycle time rather than one of zero.
    /// </summary>
    /// <remarks>Whether the item is finished, rather than removed, is the caller's to decide.</remarks>
    public static double? Days(Instant? activated, Instant? done) =>
        activated is { } start && done is { } end && end > start
            ? (end - start).TotalDays
            : null;

    /// <summary>
    /// The <paramref name="percentile"/> percent of <paramref name="days"/> kept once outliers are left out, ascending:
    /// <see cref="KpiOutlierMethod.Balanced"/> trims the same number of the fastest and the slowest,
    /// <see cref="KpiOutlierMethod.Forecasting"/> only the slowest. Keeps at least one of any values.
    /// </summary>
    /// <remarks>
    /// The cycle time report trims the same way in the browser (<c>cycle-time-report.filtering.ts</c>), so a KPI and
    /// the report agree on which items count; change both together. Integer arithmetic, so 80% of 10 items trims one
    /// from each end rather than none through floating-point error.
    /// </remarks>
    public static List<double> Trim(IEnumerable<double> days, int percentile, KpiOutlierMethod method)
    {
        var sorted = days.Order().ToList();
        var count = sorted.Count;
        if (percentile >= KpiSampling.MaxPercentile || count == 0)
            return sorted;

        if (method == KpiOutlierMethod.Forecasting)
        {
            var kept = Math.Max(1, (count * percentile + 99) / 100);
            return sorted[..kept];
        }

        var trimmed = Math.Min((count - 1) / 2, count * (100 - percentile) / 200);
        return sorted[trimmed..(count - trimmed)];
    }

    /// <summary>
    /// The statistic <paramref name="sampling"/> names over the items it keeps, with how many it kept; null for no
    /// values.
    /// </summary>
    public static (double Value, int SampleSize)? Sample(IEnumerable<double> days, KpiSampling sampling)
    {
        var kept = Trim(days, sampling.Percentile, sampling.OutlierMethod);
        if (kept.Count == 0)
            return null;

        var value = sampling.Statistic == KpiSampleStatistic.Median ? Median(kept)!.Value : kept.Average();
        return (value, kept.Count);
    }

    /// <summary>The middle value, or the mean of the middle two; null for no values.</summary>
    public static double? Median(IEnumerable<double> days)
    {
        var sorted = days.Order().ToList();
        if (sorted.Count == 0)
            return null;

        var middle = sorted.Count / 2;
        return sorted.Count % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2;
    }
}
