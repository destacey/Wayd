using Wayd.Common.Application.SystemSettings.KpiMetrics.Dtos;
using Wayd.Common.Domain.Settings;

namespace Wayd.Common.Application.SystemSettings.KpiMetrics.Queries;

public sealed record GetKpiMetricsSettingsQuery : IQuery<KpiMetricsSettingsDto>;

public sealed class GetKpiMetricsSettingsQueryHandler(ISettings<KpiMetricsSettings> settings)
    : IQueryHandler<GetKpiMetricsSettingsQuery, KpiMetricsSettingsDto>
{
    private readonly ISettings<KpiMetricsSettings> _settings = settings;

    public async Task<KpiMetricsSettingsDto> Handle(GetKpiMetricsSettingsQuery request, CancellationToken cancellationToken)
    {
        var values = await _settings.Get(cancellationToken);

        return new KpiMetricsSettingsDto { SettleDays = values.SettleDays };
    }
}
