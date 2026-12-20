using Wayd.Common.Application.Metrics.Dtos;
using Wayd.Common.Domain.Metrics;
using Wayd.Common.Domain.Settings;

namespace Wayd.Common.Application.Metrics;

/// <summary>
/// Computing a record's metric set as its pages show it: each metric over the window and sampling the set reads it
/// with, by the calculator registered for the record's subject type.
/// </summary>
/// <remarks>
/// The one place the record's page and the home page compute a set, so the two never disagree on a value.
/// </remarks>
public static class MetricSetValues
{
    /// <summary>
    /// The metrics of <paramref name="choices"/> that <see cref="MetricCatalogue"/> still knows, in order, each with
    /// its chosen window and sampling or the metric's defaults.
    /// </summary>
    public static List<(MetricChoice Choice, MetricComputation Computation)> Read(
        IEnumerable<MetricChoice> choices, SprintMetricsSettings sprintMetrics)
    {
        ArgumentNullException.ThrowIfNull(choices);
        ArgumentNullException.ThrowIfNull(sprintMetrics);

        return [.. choices
            .Select(c => (Choice: c, Metric: MetricCatalogue.Resolve(c.Code)))
            .Where(p => p.Metric.IsSuccess)
            .Select(p => (p.Choice, new MetricComputation(
                p.Metric.Value,
                p.Choice.Window ?? p.Metric.Value.Window?.Default(sprintMetrics),
                p.Choice.Sampling ?? p.Metric.Value.DefaultSampling)))];
    }

    /// <summary>
    /// The value of each of <paramref name="metrics"/> for <paramref name="subject"/>, one per metric in the order
    /// given: no value for a metric that no longer applies to the record or that no calculator computes.
    /// </summary>
    /// <param name="subject">The record, which the caller may read.</param>
    /// <param name="metrics">The metrics to compute, as <see cref="Read"/> gives them.</param>
    /// <param name="calculators">Every registered calculator; only those for the record's subject type are asked.</param>
    /// <param name="cancellationToken">Cancels the computation.</param>
    public static async Task<List<MetricValueDto>> Compute(
        ResolvedMetricSubject subject,
        IReadOnlyList<MetricComputation> metrics,
        IEnumerable<IMetricCalculator> calculators,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(subject);
        ArgumentNullException.ThrowIfNull(metrics);
        ArgumentNullException.ThrowIfNull(calculators);

        var values = new Dictionary<string, MetricValue>(StringComparer.OrdinalIgnoreCase);
        foreach (var metric in metrics.Where(m => !subject.Subject.Applies(m.Metric)))
            values[metric.Metric.Code] = MetricValue.NoValue(metric.Metric.Code, $"{metric.Metric.Name} no longer applies to {subject.Subject.Name}.");

        var applicable = metrics.Where(m => subject.Subject.Applies(m.Metric)).ToList();
        foreach (var calculator in calculators.Where(c => string.Equals(c.SubjectType, subject.SubjectType, StringComparison.OrdinalIgnoreCase)))
        {
            var mine = applicable.Where(m => !values.ContainsKey(m.Metric.Code) && calculator.Computes(m.Metric)).ToList();
            if (mine.Count == 0)
                continue;

            var computed = await calculator.Compute(subject.SubjectId, mine, cancellationToken);
            foreach (var value in computed)
                values[value.Code] = value;
        }

        return [.. metrics.Select(m => MetricValueDto.From(
            values.GetValueOrDefault(m.Metric.Code)
                ?? MetricValue.NoValue(m.Metric.Code, $"{m.Metric.Name} is not computed for {subject.Descriptor.DisplayName.ToLowerInvariant()} records.")))];
    }
}
