using Ardalis.GuardClauses;
using Wayd.Common.Domain.Enums;

namespace Wayd.Common.Domain.Kpis;

/// <summary>
/// What a module declares about one thing Wayd can compute for a KPI: its code, what it is called, its unit and
/// direction, its kind, the subject types it measures and the windows it can be measured over.
/// </summary>
/// <remarks>
/// The descriptor is what the KPI aggregate checks a metric source against. Computing a value is the module's
/// implementation in its Application project, registered beside the descriptor.
/// <para>
/// Not a record, for the reason <see cref="KpiSubjectTypeDescriptor"/> is not: <see cref="KpiMetrics"/> treats
/// re-registering the same instance as harmless and a second instance under one code as a conflict.
/// </para>
/// </remarks>
public sealed class KpiMetricDescriptor
{
    /// <summary>The longest code the <c>MetricCode</c> column holds.</summary>
    public const int CodeMaxLength = 64;

    /// <summary>
    /// The windows Wayd can take a metric's snapshots over. A per-period window needs a period cadence and a
    /// point-in-time one a reading of the present, neither of which a metric schedule has yet.
    /// </summary>
    public static IReadOnlySet<KpiWindowKind> SchedulableWindows { get; } = new HashSet<KpiWindowKind> { KpiWindowKind.Cumulative, KpiWindowKind.Rolling };

    /// <param name="code">
    /// Stable identifier, persisted on every KPI it sources, such as <c>work.team-cycle-time</c>. <strong>Never change
    /// one after it ships</strong>: renaming it leaves every KPI that names it without a source.
    /// </param>
    /// <param name="name">What the metric is called when choosing one.</param>
    /// <param name="description">What it measures and how, for someone choosing it.</param>
    /// <param name="unit">The unit a value is in, offered as the KPI's suffix, such as "days".</param>
    /// <param name="direction">Which way is better, offered as the KPI's direction.</param>
    /// <param name="kind">What sort of quantity it measures.</param>
    /// <param name="subjectTypes">The registered subject type keys it can measure.</param>
    /// <param name="supportedWindows">The windows it can be measured over, all of them <see cref="SchedulableWindows"/>.</param>
    /// <param name="defaultWindow">The window offered when the metric is chosen, one of <paramref name="supportedWindows"/>.</param>
    /// <param name="defaultSampling">
    /// For a metric measured over a sample of items: the sampling a KPI uses when it names none. Null for a metric that
    /// takes no sampling.
    /// </param>
    public KpiMetricDescriptor(
        string code,
        string name,
        string description,
        string? unit,
        KpiTargetDirection direction,
        KpiMetricKind kind,
        IReadOnlyCollection<string> subjectTypes,
        IReadOnlyCollection<KpiWindowKind> supportedWindows,
        KpiMeasurementWindow defaultWindow,
        KpiSampling? defaultSampling = null)
    {
        if (defaultSampling?.Validate() is { } samplingError)
            throw new ArgumentException(samplingError, nameof(defaultSampling));

        Code = Guard.Against.NullOrWhiteSpace(code, nameof(code)).Trim();
        Name = Guard.Against.NullOrWhiteSpace(name, nameof(name)).Trim();
        Description = Guard.Against.NullOrWhiteSpace(description, nameof(description)).Trim();
        Unit = string.IsNullOrWhiteSpace(unit) ? null : unit.Trim();
        Direction = Guard.Against.EnumOutOfRange(direction, nameof(direction));
        Kind = Guard.Against.EnumOutOfRange(kind, nameof(kind));
        Guard.Against.NullOrEmpty(subjectTypes, nameof(subjectTypes));
        Guard.Against.NullOrEmpty(supportedWindows, nameof(supportedWindows));
        Guard.Against.Null(defaultWindow, nameof(defaultWindow));

        if (Code.Length > CodeMaxLength)
            throw new ArgumentException($"'{Code}' is longer than {CodeMaxLength} characters.", nameof(code));

        if (supportedWindows.Any(w => !SchedulableWindows.Contains(w)))
            throw new ArgumentException($"A metric can only be measured over {string.Join(" or ", SchedulableWindows)} windows.", nameof(supportedWindows));

        SubjectTypes = new HashSet<string>(subjectTypes.Select(s => s.Trim()), StringComparer.OrdinalIgnoreCase);
        SupportedWindows = new HashSet<KpiWindowKind>(supportedWindows);
        DefaultWindow = defaultWindow;
        DefaultSampling = defaultSampling;

        if (!Supports(defaultWindow))
            throw new ArgumentException("The default window must be one the metric supports.", nameof(defaultWindow));
    }

    /// <summary>Stable identifier persisted on every KPI it sources.</summary>
    public string Code { get; }

    /// <summary>What the metric is called.</summary>
    public string Name { get; }

    /// <summary>What it measures and how.</summary>
    public string Description { get; }

    /// <summary>The unit a value is in, or null when it has none.</summary>
    public string? Unit { get; }

    /// <summary>Which way is better.</summary>
    public KpiTargetDirection Direction { get; }

    /// <summary>What sort of quantity it measures.</summary>
    public KpiMetricKind Kind { get; }

    /// <summary>The subject type keys it can measure.</summary>
    public IReadOnlySet<string> SubjectTypes { get; }

    /// <summary>The window kinds it can be measured over.</summary>
    public IReadOnlySet<KpiWindowKind> SupportedWindows { get; }

    /// <summary>The window offered when the metric is chosen.</summary>
    public KpiMeasurementWindow DefaultWindow { get; }

    /// <summary>
    /// The sampling a KPI uses when it names none, for a metric measured over a sample of items; null for a metric
    /// that takes no sampling.
    /// </summary>
    public KpiSampling? DefaultSampling { get; }

    /// <summary>Whether a KPI can choose how the metric samples its items.</summary>
    public bool TakesSampling => DefaultSampling is not null;

    /// <summary>Whether it can measure records of the given subject type.</summary>
    public bool AppliesTo(string subjectType) => SubjectTypes.Contains(subjectType);

    /// <summary>Whether it can be measured over the given window.</summary>
    public bool Supports(KpiMeasurementWindow window) =>
        SupportedWindows.Contains(window.Kind)
        && (window.Kind != KpiWindowKind.Rolling || window.RollingUnit == KpiRollingUnit.Days);
}
