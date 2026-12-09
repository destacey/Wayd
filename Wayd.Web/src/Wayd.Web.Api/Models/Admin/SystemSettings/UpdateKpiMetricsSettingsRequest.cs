using Wayd.Common.Application.SystemSettings.KpiMetrics.Commands;
using Wayd.Common.Domain.Settings;

namespace Wayd.Web.Api.Models.Admin.SystemSettings;

/// <summary>The organization-wide KPI metrics settings to save, replacing the current values.</summary>
public sealed record UpdateKpiMetricsSettingsRequest
{
    /// <summary>
    /// How many days after its snapshot day a computed KPI value is recalculated once and made final. From 2 to 90.
    /// </summary>
    public int SettleDays { get; set; }

    public UpdateKpiMetricsSettingsCommand ToUpdateKpiMetricsSettingsCommand() => new(SettleDays);
}

public sealed class UpdateKpiMetricsSettingsRequestValidator : CustomValidator<UpdateKpiMetricsSettingsRequest>
{
    public UpdateKpiMetricsSettingsRequestValidator()
    {
        RuleFor(r => r.SettleDays)
            .InclusiveBetween(KpiMetricsSettings.MinSettleDays, KpiMetricsSettings.MaxSettleDays);
    }
}
