using Ardalis.GuardClauses;
using Wayd.Common.Domain.Enums;
using Wayd.Common.Domain.Metrics;

namespace Wayd.Common.Domain.Kpis;

/// <summary>
/// What a KPI needs to be computed from a metric in <see cref="MetricCatalogue"/>: the metric, the direction offered
/// as the KPI's, and the windows the KPI can be measured over.
/// </summary>
/// <remarks>
/// The descriptor is what the KPI aggregate checks a metric source against. Computing a value is the module's
/// implementation in its Application project, registered beside the descriptor. A metric with no KPI descriptor is
/// shown only on records' pages and is never a KPI's source.
/// <para>
/// Not a record, for the reason <see cref="KpiSubjectTypeDescriptor"/> is not: <see cref="KpiMetrics"/> treats
/// re-registering the same instance as harmless and a second instance under one code as a conflict.
/// </para>
/// </remarks>
public sealed class KpiMetricDescriptor
{
    /// <summary>The longest code the <c>MetricCode</c> column holds.</summary>
    public const int CodeMaxLength = MetricDescriptor.CodeMaxLength;

    /// <summary>
    /// The windows Wayd can take a metric's snapshots over. A per-period window needs a period cadence and a
    /// point-in-time one a reading of the present, neither of which a metric schedule has yet.
    /// </summary>
    public static IReadOnlySet<KpiWindowKind> SchedulableWindows { get; } = new HashSet<KpiWindowKind> { KpiWindowKind.Cumulative, KpiWindowKind.Rolling };

    /// <param name="metric">The metric a KPI is computed from. Its code is persisted on every KPI it sources.</param>
    /// <param name="direction">Which way is better, offered as the KPI's direction.</param>
    /// <param name="supportedWindows">The windows it can be measured over, all of them <see cref="SchedulableWindows"/>.</param>
    /// <param name="defaultWindow">The window offered when the metric is chosen, one of <paramref name="supportedWindows"/>.</param>
    /// <exception cref="ArgumentException">
    /// The metric is computed in the team's sizing method. A KPI's values, baseline and target must stay one measure,
    /// and a team's sizing method can change between two of them.
    /// </exception>
    public KpiMetricDescriptor(
        MetricDescriptor metric,
        KpiTargetDirection direction,
        IReadOnlyCollection<KpiWindowKind> supportedWindows,
        KpiMeasurementWindow defaultWindow)
    {
        Metric = Guard.Against.Null(metric, nameof(metric));
        Direction = Guard.Against.EnumOutOfRange(direction, nameof(direction));
        Guard.Against.NullOrEmpty(supportedWindows, nameof(supportedWindows));
        Guard.Against.Null(defaultWindow, nameof(defaultWindow));

        if (metric.Unit.FollowsSizing)
            throw new ArgumentException($"{metric.Name} is computed in the team's sizing method, which a KPI's values cannot follow.", nameof(metric));

        if (supportedWindows.Any(w => !SchedulableWindows.Contains(w)))
            throw new ArgumentException($"A metric can only be measured over {string.Join(" or ", SchedulableWindows)} windows.", nameof(supportedWindows));

        SupportedWindows = new HashSet<KpiWindowKind>(supportedWindows);
        DefaultWindow = defaultWindow;

        if (!Supports(defaultWindow))
            throw new ArgumentException("The default window must be one the metric supports.", nameof(defaultWindow));
    }

    /// <summary>The metric a KPI is computed from.</summary>
    public MetricDescriptor Metric { get; }

    /// <summary>Stable identifier persisted on every KPI it sources.</summary>
    public string Code => Metric.Code;

    /// <summary>What the metric is called.</summary>
    public string Name => Metric.Name;

    /// <summary>What it measures and how.</summary>
    public string Description => Metric.Description;

    /// <summary>The unit a value is in, offered as the KPI's suffix, or null when it has none.</summary>
    public string? Unit => Metric.Unit.Label;

    /// <summary>Which way is better.</summary>
    public KpiTargetDirection Direction { get; }

    /// <summary>What sort of quantity it measures.</summary>
    public KpiMetricKind Kind => Metric.Kind;

    /// <summary>The subject type keys it can measure.</summary>
    public IReadOnlySet<string> SubjectTypes => Metric.SubjectTypes;

    /// <summary>The window kinds it can be measured over.</summary>
    public IReadOnlySet<KpiWindowKind> SupportedWindows { get; }

    /// <summary>The window offered when the metric is chosen.</summary>
    public KpiMeasurementWindow DefaultWindow { get; }

    /// <summary>
    /// The sampling a KPI uses when it names none, for a metric measured over a sample of items; null for a metric
    /// that takes no sampling.
    /// </summary>
    public KpiSampling? DefaultSampling => Metric.DefaultSampling;

    /// <summary>Whether a KPI can choose how the metric samples its items.</summary>
    public bool TakesSampling => Metric.TakesSampling;

    /// <summary>Whether it can measure records of the given subject type.</summary>
    public bool AppliesTo(string subjectType) => Metric.AppliesTo(subjectType);

    /// <summary>Whether it can be measured over the given window.</summary>
    public bool Supports(KpiMeasurementWindow window) =>
        SupportedWindows.Contains(window.Kind)
        && (window.Kind != KpiWindowKind.Rolling || window.RollingUnit == KpiRollingUnit.Days);
}
