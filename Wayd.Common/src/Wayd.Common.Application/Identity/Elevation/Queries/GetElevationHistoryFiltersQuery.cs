using Wayd.Common.Application.Identity.Elevation.Dtos;
using Wayd.Common.Application.Persistence;
using Wayd.Common.Domain.Authorization;

namespace Wayd.Common.Application.Identity.Elevation.Queries;

/// <summary>
/// The people and areas the history of admin access can be narrowed to. Separate from the user list, which whoever
/// reads the history may not be allowed to see.
/// </summary>
public sealed record GetElevationHistoryFiltersQuery : IQuery<ElevationHistoryFiltersDto>;

public sealed class GetElevationHistoryFiltersQueryHandler(IActivityLogDbContext activityLogDbContext, IWaydDbContext waydDbContext)
    : IQueryHandler<GetElevationHistoryFiltersQuery, ElevationHistoryFiltersDto>
{
    private readonly IActivityLogDbContext _activityLogDbContext = activityLogDbContext;
    private readonly IWaydDbContext _waydDbContext = waydDbContext;

    public async Task<ElevationHistoryFiltersDto> Handle(GetElevationHistoryFiltersQuery request, CancellationToken cancellationToken)
    {
        var userIds = await _activityLogDbContext.StartedElevations()
            .Select(s => s.AggregateId)
            .Distinct()
            .ToListAsync(cancellationToken);
        var people = await _waydDbContext.ReadPeople(userIds, cancellationToken);

        return new ElevationHistoryFiltersDto(
            [.. people.Values.OrderBy(p => string.IsNullOrEmpty(p.Name)).ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ThenBy(p => p.Id)],
            [.. Enum.GetValues<ElevationArea>().Select(a => new ElevationFilterAreaDto(a, a.GetDisplayName()))]);
    }
}
