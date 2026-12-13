using NodaTime;
using Wayd.Common.Application.Kpis.Metrics;
using Wayd.Common.Domain.Enums;
using Wayd.Common.Domain.Kpis;
using Wayd.Common.Domain.Metrics;

namespace Wayd.Common.Application.Tests.Infrastructure;

/// <summary>
/// A metric on the harness's subject type whose value for each period end the test sets; a period end it was not
/// given has no value.
/// </summary>
public sealed class FakeKpiMetric : IKpiMetric
{
    /// <summary>The metric's registration: a duration, cumulative or rolling over days.</summary>
    public static readonly KpiMetricDescriptor Cycle = new(
        new MetricDescriptor(
            "test.kpi-handlers.cycle-time",
            "Gadget cycle time",
            "Median days a gadget takes.",
            KpiMetricKind.Duration,
            MetricUnit.Fixed("days"),
            [KpiTestHarness.Gadget.Key]),
        KpiTargetDirection.Decrease,
        [KpiWindowKind.Cumulative, KpiWindowKind.Rolling],
        KpiMeasurementWindow.Rolling(90, KpiRollingUnit.Days));

    private readonly Dictionary<LocalDate, KpiMetricResult> _values = [];
    private readonly HashSet<Guid> _throwsFor = [];
    private readonly Dictionary<LocalDate, Instant> _changedAt = [];

    public KpiMetricDescriptor Descriptor => Cycle;

    /// <summary>The periods asked for, in order.</summary>
    public List<KpiPeriod> Asked { get; } = [];

    /// <summary>Has the metric return <paramref name="value"/> over <paramref name="sampleSize"/> items for a period ending on <paramref name="periodEnd"/>.</summary>
    public FakeKpiMetric Returns(LocalDate periodEnd, double value, int sampleSize = 10)
    {
        _values[periodEnd] = KpiMetricResult.Of(value, sampleSize);
        return this;
    }

    /// <summary>Has the metric throw for <paramref name="subjectId"/>, as a query timing out would.</summary>
    public FakeKpiMetric ThrowsFor(Guid subjectId)
    {
        _throwsFor.Add(subjectId);
        return this;
    }

    /// <summary>Has the data behind a period ending on <paramref name="periodEnd"/> last change at <paramref name="at"/>; other periods cannot tell.</summary>
    public FakeKpiMetric ChangedAt(LocalDate periodEnd, Instant at)
    {
        _changedAt[periodEnd] = at;
        return this;
    }

    /// <summary>Has <see cref="LastChanged"/> answer one value fewer than it was asked for, as a faulty metric might.</summary>
    public bool AnswersOneShort { get; set; }

    /// <summary>The instant set with <see cref="ChangedAt"/> for each period's end, or null where none was set; throws for a subject set with <see cref="ThrowsFor"/>.</summary>
    public Task<IReadOnlyList<Instant?>> LastChanged(Guid subjectId, IReadOnlyList<KpiPeriod> periods, CancellationToken cancellationToken) =>
        _throwsFor.Contains(subjectId)
            ? throw new TimeoutException("The metric query timed out.")
            : Task.FromResult<IReadOnlyList<Instant?>>(
            periods
                .Select(p => _changedAt.TryGetValue(p.End, out var at) ? at : (Instant?)null)
                .Take(AnswersOneShort ? periods.Count - 1 : periods.Count)
                .ToList());

    public Task<KpiMetricResult> Measure(Guid subjectId, KpiPeriod period, KpiSampling? sampling, CancellationToken cancellationToken)
    {
        if (_throwsFor.Contains(subjectId))
            throw new TimeoutException("The metric query timed out.");

        Asked.Add(period);
        return Task.FromResult(_values.GetValueOrDefault(period.End) ?? KpiMetricResult.NoValue("Nothing finished."));
    }
}
