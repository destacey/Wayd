using Ardalis.GuardClauses;
using Wayd.Common.Domain.Settings;

namespace Wayd.Common.Domain.Metrics;

/// <summary>
/// The window a metric takes as a setting on a record's page: what it counts, the lengths it may be set to, and its
/// default.
/// </summary>
/// <remarks>
/// Not a KPI's window: a KPI is measured over a <see cref="Kpis.KpiMeasurementWindow"/> of its own, chosen on the
/// KPI.
/// </remarks>
public sealed record MetricWindowSetting
{
    /// <summary>The fewest days a window in days may hold.</summary>
    public const int MinDays = 7;

    /// <summary>The most days a window in days may hold.</summary>
    public const int MaxDays = 365;

    private MetricWindowSetting(MetricWindowUnit unit, int? defaultLength, int minLength, int maxLength)
    {
        Unit = unit;
        DefaultLength = defaultLength;
        MinLength = minLength;
        MaxLength = maxLength;
    }

    /// <summary>What the window counts.</summary>
    public MetricWindowUnit Unit { get; }

    /// <summary>
    /// The length a window takes until one is chosen; null when it follows the organization's sprint window
    /// (<see cref="SprintMetricsSettings.SprintWindow"/>).
    /// </summary>
    public int? DefaultLength { get; }

    /// <summary>Whether the default length is the organization's sprint window rather than a number of its own.</summary>
    public bool FollowsSprintWindow => DefaultLength is null;

    /// <summary>The shortest length the window may be set to.</summary>
    public int MinLength { get; }

    /// <summary>The longest length the window may be set to.</summary>
    public int MaxLength { get; }

    /// <summary>
    /// A window of a record's most recent periods, by default as many as the organization's sprint window, and
    /// within the same limits that setting has.
    /// </summary>
    public static MetricWindowSetting SprintWindow { get; } = new(
        MetricWindowUnit.Periods, null, SprintMetricsSettings.MinSprintWindow, SprintMetricsSettings.MaxSprintWindow);

    /// <summary>A window of days, <paramref name="defaultDays"/> long until one is chosen, from <see cref="MinDays"/> to <see cref="MaxDays"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="defaultDays"/> is outside those limits.</exception>
    public static MetricWindowSetting Days(int defaultDays)
    {
        if (defaultDays is < MinDays or > MaxDays)
            throw new ArgumentOutOfRangeException(nameof(defaultDays), defaultDays, $"A window in days must hold from {MinDays} to {MaxDays} days.");

        return new MetricWindowSetting(MetricWindowUnit.Days, defaultDays, MinDays, MaxDays);
    }

    /// <summary>The window a record uses until it chooses one, given the organization's sprint metrics settings.</summary>
    public MetricWindow Default(SprintMetricsSettings sprintMetrics) =>
        new(DefaultLength ?? Guard.Against.Null(sprintMetrics, nameof(sprintMetrics)).SprintWindow, Unit);

    /// <summary>Whether <paramref name="window"/> counts what this setting counts and is within its limits.</summary>
    public bool Allows(MetricWindow window) =>
        window.Unit == Unit && window.Length >= MinLength && window.Length <= MaxLength;
}
