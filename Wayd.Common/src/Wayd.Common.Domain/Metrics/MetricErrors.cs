namespace Wayd.Common.Domain.Metrics;

/// <summary>The failures resolving a metric from <see cref="MetricCatalogue"/> reports.</summary>
public static class MetricErrors
{
    /// <summary>No metric code was given.</summary>
    public const string MetricRequired = "A metric is required.";

    /// <summary>A metric code no module registered.</summary>
    public static string UnknownMetric(string code) => $"'{code}' is not a metric Wayd can compute.";
}
