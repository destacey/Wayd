using Wayd.Common.Application.Activities;
using Wayd.Common.Application.Activities.Dtos;
using Wayd.Common.Domain.ModuleManagement;

namespace Wayd.Common.Application.ModuleManagement.Queries;

/// <summary>When a module was seeded and turned on or off, newest first.</summary>
public sealed record GetModuleActivitiesQuery(string Name, PageRequest Paging)
    : IQuery<Result<PagedResponse<ActivityLogDto>>>, IPagedQuery;

/// <summary>Bounds the page a caller may ask for.</summary>
public sealed class GetModuleActivitiesQueryValidator : PagedQueryValidator<GetModuleActivitiesQuery>;

/// <summary>Handles <see cref="GetModuleActivitiesQuery"/>; fails for a key no module has.</summary>
public sealed class GetModuleActivitiesQueryHandler(IActivityLogReader activityLogReader)
    : IQueryHandler<GetModuleActivitiesQuery, Result<PagedResponse<ActivityLogDto>>>
{
    private readonly IActivityLogReader _activityLogReader = activityLogReader;

    public async Task<Result<PagedResponse<ActivityLogDto>>> Handle(GetModuleActivitiesQuery request, CancellationToken cancellationToken)
    {
        var module = Modules.Find(request.Name);
        if (module is null)
            return Result.Failure<PagedResponse<ActivityLogDto>>($"No module is named '{request.Name}'.");

        return await _activityLogReader.Read(
            ModuleSwitch.IdFor(module.Name),
            aggregateType: "ModuleSwitch",
            paging: request.Paging,
            cancellationToken: cancellationToken);
    }
}
