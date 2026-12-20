using Wayd.Common.Domain.Enums.Organization;
using Wayd.Common.Domain.Kpis;
using Wayd.Common.Domain.Metrics;

namespace Wayd.Common.Application.Metrics;

/// <summary>
/// Computes a module's metrics for the records of one subject type, as their pages show them: each over the window
/// and sampling the record's metric set chose.
/// </summary>
/// <remarks>
/// A module implements this once per subject type, in its own Application project, and Infrastructure registers it.
/// It takes every metric it computes in one call, so metrics that share work (a team's sprint metrics read the same
/// sprints) compute it once. The implementation must be <c>public</c>: Wolverine's generated handlers construct it.
/// <para>
/// <strong>No value is an answer.</strong> A metric with nothing to sample returns <see cref="MetricValue.NoValue"/>;
/// a count with nothing to count is a real zero.
/// </para>
/// </remarks>
public interface IMetricCalculator
{
    /// <summary>The subject type whose records it computes for, such as <c>organization.team</c>.</summary>
    string SubjectType { get; }

    /// <summary>Whether it computes <paramref name="metric"/>.</summary>
    bool Computes(MetricDescriptor metric);

    /// <summary>
    /// The value of each of <paramref name="metrics"/> for the record, one per metric in the order given. The caller
    /// has checked that the caller may read the record and that each metric applies to it.
    /// </summary>
    Task<IReadOnlyList<MetricValue>> Compute(Guid subjectId, IReadOnlyList<MetricComputation> metrics, CancellationToken cancellationToken);
}

/// <summary>One metric to compute, as the record's set reads it.</summary>
/// <param name="Metric">The metric.</param>
/// <param name="Window">The window to compute it over; null for a metric that takes none.</param>
/// <param name="Sampling">How to sample its items; null for a metric that takes no sampling.</param>
public sealed record MetricComputation(MetricDescriptor Metric, MetricWindow? Window, KpiSampling? Sampling);

/// <summary>What a metric made of a record's data: a value, or why it has none.</summary>
/// <param name="Code">The metric's code.</param>
/// <param name="Value">
/// The value, in the metric's unit: a ratio as a fraction from 0 to 1, a duration in days. Null when there is none.
/// </param>
/// <param name="SizingMethod">
/// The sizing method an amount or ratio of amounts was computed in, for a metric whose unit follows sizing; null for
/// any other.
/// </param>
/// <param name="SampleSize">How many items, sprints or periods the value was computed over; null when it is not a sample.</param>
/// <param name="NoValueReason">Why there is no value, for the person reading the page; null when there is one.</param>
public sealed record MetricValue(string Code, double? Value, SizingMethod? SizingMethod, int? SampleSize, string? NoValueReason)
{
    /// <summary>A value computed over <paramref name="sampleSize"/> items, sprints or periods.</summary>
    public static MetricValue Of(string code, double value, SizingMethod? sizingMethod = null, int? sampleSize = null) =>
        new(code, value, sizingMethod, sampleSize, null);

    /// <summary>No value, for the reason given.</summary>
    public static MetricValue NoValue(string code, string reason, SizingMethod? sizingMethod = null) =>
        new(code, null, sizingMethod, null, reason);
}
