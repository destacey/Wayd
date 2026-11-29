namespace Wayd.Common.Application.SystemSettings.KpiMetrics.Dtos;

public sealed record KpiMetricsSettingsDto
{
    /// <summary>
    /// How many days after its snapshot day a computed KPI value is recalculated once and made final.
    /// </summary>
    public int SettleDays { get; init; }
}
