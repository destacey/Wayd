namespace Wayd.Common.Application.SystemSettings.KpiMetrics.Dtos;

/// <summary>
/// Organization-wide settings for how KPI values are computed. Returned by the get KPI metrics settings endpoint.
/// </summary>
public sealed record KpiMetricsSettingsDto
{
    /// <summary>
    /// How many days after its snapshot day a computed KPI value is recalculated once and made final.
    /// </summary>
    public int SettleDays { get; init; }
}
