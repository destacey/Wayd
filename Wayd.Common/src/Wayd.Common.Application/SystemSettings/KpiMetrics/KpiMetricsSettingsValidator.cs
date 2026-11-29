using Wayd.Common.Domain.Settings;

namespace Wayd.Common.Application.SystemSettings.KpiMetrics;

public sealed class KpiMetricsSettingsValidator : AbstractValidator<KpiMetricsSettings>
{
    public KpiMetricsSettingsValidator()
    {
        RuleFor(s => s.SettleDays)
            .InclusiveBetween(KpiMetricsSettings.MinSettleDays, KpiMetricsSettings.MaxSettleDays);
    }
}
