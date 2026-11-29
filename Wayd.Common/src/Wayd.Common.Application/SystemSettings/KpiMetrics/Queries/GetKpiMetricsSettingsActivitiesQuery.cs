using Wayd.Common.Application.Activities;
using Wayd.Common.Application.Activities.Dtos;
using Wayd.Common.Domain.Settings;

namespace Wayd.Common.Application.SystemSettings.KpiMetrics.Queries;

/// <summary>
/// The KPI metrics settings' change history, newest first. Empty until the section is first saved.
/// </summary>
public sealed record GetKpiMetricsSettingsActivitiesQuery(PageRequest Paging)
    : IQuery<PagedResponse<ActivityLogDto>>, IPagedQuery;

/// <summary>Bounds the page a caller may ask for.</summary>
public sealed class GetKpiMetricsSettingsActivitiesQueryValidator : PagedQueryValidator<GetKpiMetricsSettingsActivitiesQuery>;

public sealed class GetKpiMetricsSettingsActivitiesQueryHandler(IActivityLogReader activityLogReader)
    : IQueryHandler<GetKpiMetricsSettingsActivitiesQuery, PagedResponse<ActivityLogDto>>
{
    private readonly IActivityLogReader _activityLogReader = activityLogReader;

    public Task<PagedResponse<ActivityLogDto>> Handle(GetKpiMetricsSettingsActivitiesQuery request, CancellationToken cancellationToken) =>
        _activityLogReader.Read(
            SystemSettingsSection.IdFor<KpiMetricsSettings>(),
            aggregateType: "SystemSettingsSection",
            paging: request.Paging,
            cancellationToken: cancellationToken);
}
