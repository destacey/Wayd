namespace Wayd.Common.Domain.Metrics;

/// <summary>The failures resolving a metric from <see cref="MetricCatalogue"/>, and saving a metric set, report.</summary>
public static class MetricErrors
{
    /// <summary>No metric code was given.</summary>
    public const string MetricRequired = "A metric is required.";

    /// <summary>A metric code no module registered.</summary>
    public static string UnknownMetric(string code) => $"'{code}' is not a metric Wayd can compute.";

    /// <summary>A metric set with no metrics, which would show nothing.</summary>
    public const string SetEmpty = "A metric set needs at least one metric.";

    /// <summary>A metric set longer than <see cref="MetricSet.MaxMetrics"/>.</summary>
    public static readonly string SetTooLong = $"A metric set holds at most {MetricSet.MaxMetrics} metrics.";

    /// <summary>A metric set that names one metric more than once.</summary>
    public const string MetricRepeated = "A metric set names each metric once.";
}
