using Ardalis.GuardClauses;
using Wayd.Common.Domain.Kpis;

namespace Wayd.Common.Domain.Metrics;

/// <summary>
/// One metric in a record's metric set: which metric, whether the home page shows it, and how it is read.
/// </summary>
/// <remarks>
/// A setting left null follows the metric's default (<see cref="MetricDescriptor.Window"/>,
/// <see cref="MetricDescriptor.DefaultSampling"/>) as it is when the metric is computed, so a change to the default
/// reaches every record that never chose its own.
/// </remarks>
/// <param name="Code">The metric's code, as <see cref="MetricCatalogue"/> registers it.</param>
/// <param name="ShowOnHome">Whether the home page shows the metric as well as the record's own page.</param>
/// <param name="Window">The window it is computed over; null for the metric's default, or for a metric with none.</param>
/// <param name="Sampling">
/// How its items are sampled; null for the metric's default, or for a metric that takes no sampling.
/// </param>
public sealed record MetricChoice(string Code, bool ShowOnHome = true, MetricWindow? Window = null, KpiSampling? Sampling = null)
{
    /// <summary>The metric as a default set holds it: shown on the home page, read with its defaults.</summary>
    public static MetricChoice Default(MetricDescriptor metric) =>
        new(Guard.Against.Null(metric, nameof(metric)).Code);

    /// <summary>
    /// Why these settings cannot be used for <paramref name="metric"/>, or null when they can: a window the metric
    /// does not take or outside its limits, or a sampling it does not take or that is not valid.
    /// </summary>
    public string? Validate(MetricDescriptor metric)
    {
        Guard.Against.Null(metric, nameof(metric));

        if (Window is { } window)
        {
            if (metric.Window is not { } setting)
                return $"{metric.Name} takes no window.";
            if (!setting.Allows(window))
                return $"{metric.Name}'s window must be from {setting.MinLength} to {setting.MaxLength} {setting.Unit.ToString().ToLowerInvariant()}.";
        }

        if (Sampling is { } sampling)
        {
            if (!metric.TakesSampling)
                return $"{metric.Name} takes no sampling.";
            if (sampling.Validate() is { } error)
                return error;
        }

        return null;
    }
}
