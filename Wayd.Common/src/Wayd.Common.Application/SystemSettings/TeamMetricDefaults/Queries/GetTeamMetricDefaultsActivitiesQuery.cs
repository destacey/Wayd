using Wayd.Common.Application.Activities;
using Wayd.Common.Application.Activities.Dtos;
using Wayd.Common.Domain.Settings;

namespace Wayd.Common.Application.SystemSettings.TeamMetricDefaults.Queries;

/// <summary>
/// The default team metric sets' change history, newest first. Empty until an organization first chooses one.
/// </summary>
public sealed record GetTeamMetricDefaultsActivitiesQuery(PageRequest Paging)
    : IQuery<PagedResponse<ActivityLogDto>>, IPagedQuery;

/// <summary>Bounds the page a caller may ask for.</summary>
public sealed class GetTeamMetricDefaultsActivitiesQueryValidator : PagedQueryValidator<GetTeamMetricDefaultsActivitiesQuery>;

/// <summary>Reads the section's activity, which is kept under an id derived from its key.</summary>
public sealed class GetTeamMetricDefaultsActivitiesQueryHandler(IActivityLogReader activityLogReader)
    : IQueryHandler<GetTeamMetricDefaultsActivitiesQuery, PagedResponse<ActivityLogDto>>
{
    private readonly IActivityLogReader _activityLogReader = activityLogReader;

    public Task<PagedResponse<ActivityLogDto>> Handle(GetTeamMetricDefaultsActivitiesQuery request, CancellationToken cancellationToken) =>
        _activityLogReader.Read(
            SystemSettingsSection.IdFor<TeamMetricDefaultsSettings>(),
            aggregateType: "SystemSettingsSection",
            paging: request.Paging,
            cancellationToken: cancellationToken);
}
