using Wayd.Common.Domain.Kpis;

namespace Wayd.Common.Application.Kpis.Metrics;

/// <summary>
/// Computes one registered metric for a record over a span of days.
/// </summary>
/// <remarks>
/// A module implements this once per metric, in its own Application project, beside the
/// <see cref="KpiMetricDescriptor"/> it registers with <see cref="KpiMetrics"/>; Infrastructure registers both. The
/// implementation must be <c>public</c>: Wolverine's generated handlers construct it directly.
/// <para>
/// <strong>Any past span, not only the latest.</strong> Backfill, settling and recalculation all ask for spans long
/// over, so a metric must compute from what the data says about those days, never from the record's state now.
/// </para>
/// <para>
/// <strong>No value is an answer.</strong> A metric whose sample is empty, or whose data is known to be incomplete,
/// returns <see cref="KpiMetricResult.NoValue"/>, and nothing is recorded. A count with nothing to count is a real
/// zero and is returned as one.
/// </para>
/// </remarks>
public interface IKpiMetric
{
    /// <summary>What the metric is, as registered.</summary>
    KpiMetricDescriptor Descriptor { get; }

    /// <summary>The metric for the record over the days of <paramref name="period"/>, both inclusive.</summary>
    /// <param name="subjectId">The record, of one of the descriptor's subject types.</param>
    /// <param name="period">The days to measure, counted in the record's own time zone.</param>
    /// <param name="sampling">
    /// How to sample the items, for a metric whose descriptor has a <see cref="KpiMetricDescriptor.DefaultSampling"/>;
    /// null for any other.
    /// </param>
    /// <param name="cancellationToken">Cancels the computation.</param>
    Task<KpiMetricResult> Measure(Guid subjectId, KpiPeriod period, KpiSampling? sampling, CancellationToken cancellationToken);

    /// <summary>
    /// The latest moment Wayd wrote any of the data a value over each of <paramref name="periods"/> is computed from,
    /// one per period in the order given; null for a period with no such data or when the metric cannot tell.
    /// </summary>
    /// <remarks>
    /// A value computed before this moment may no longer be what the metric would compute, so it is shown as possibly
    /// stale. The answer should be cheap for many periods at once: it is read every time a KPI's history is opened.
    /// Without an implementation the metric cannot tell, and nothing it computed is ever shown as stale.
    /// </remarks>
    /// <param name="subjectId">The record, of one of the descriptor's subject types.</param>
    /// <param name="periods">The spans of the values asked about, counted in the record's own time zone.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    Task<IReadOnlyList<Instant?>> LastChanged(Guid subjectId, IReadOnlyList<KpiPeriod> periods, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Instant?>>(new Instant?[periods.Count]);
}

/// <summary>
/// What a metric made of a span: a value, or why it has none.
/// </summary>
/// <param name="Value">The value, or null when there is none.</param>
/// <param name="NoValueReason">Why there is no value, for the logs; null when there is one.</param>
public sealed record KpiMetricResult(KpiComputedValue? Value, string? NoValueReason)
{
    /// <summary>A value computed over <paramref name="sampleSize"/> items.</summary>
    public static KpiMetricResult Of(double value, int? sampleSize) => new(new KpiComputedValue(value, sampleSize), null);

    /// <summary>No value, for the reason given.</summary>
    public static KpiMetricResult NoValue(string reason) => new(null, reason);
}
