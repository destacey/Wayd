namespace Wayd.Common.Domain.Settings;

/// <summary>
/// Organization-wide settings for KPIs whose values Wayd computes from a metric.
/// </summary>
public sealed record KpiMetricsSettings : ISettingsSection<KpiMetricsSettings>
{
    /// <summary>
    /// The shortest settle period. A snapshot is taken the day after its snapshot day, so one day would make it final
    /// at once and it would never be recalculated.
    /// </summary>
    public const int MinSettleDays = 2;

    /// <summary>The longest settle period: beyond a quarter a value stays provisional too long to be useful.</summary>
    public const int MaxSettleDays = 90;

    public static string Key => "kpiMetrics";

    /// <summary>
    /// How many days after its snapshot day a computed value is recalculated once and made final, so work that
    /// syncs in late, or is closed with an earlier done date, still counts.
    /// </summary>
    public int SettleDays { get; init; } = 14;
}
