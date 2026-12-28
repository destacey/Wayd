using Wayd.Common.Application.Persistence;

namespace Wayd.Common.Application.Identity.Elevation.Queries;

/// <summary>
/// The values one field of the history of admin access holds, for its column's filter. The people come from the
/// history, not the user list, which whoever reads the history may not be allowed to see.
/// </summary>
public sealed record GetElevationHistoryFilterOptionsQuery(string? Field, string? Search = null, int Limit = 100)
    : IQuery<ListFilterOptionsDto>, IListFilterOptionsQuery;

/// <summary>Refuses a field whose values the history does not list, and a limit or search out of bounds.</summary>
public sealed class GetElevationHistoryFilterOptionsQueryValidator()
    : ListFilterOptionsQueryValidator<GetElevationHistoryFilterOptionsQuery, ElevationHistoryRow>(GetElevationHistoryQuery.Fields);

public sealed class GetElevationHistoryFilterOptionsQueryHandler(
    IActivityLogDbContext activityLogDbContext,
    IWaydDbContext waydDbContext,
    IDateTimeProvider dateTimeProvider)
    : IQueryHandler<GetElevationHistoryFilterOptionsQuery, ListFilterOptionsDto>
{
    private readonly IActivityLogDbContext _activityLogDbContext = activityLogDbContext;
    private readonly IWaydDbContext _waydDbContext = waydDbContext;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;

    public async Task<ListFilterOptionsDto> Handle(GetElevationHistoryFilterOptionsQuery request, CancellationToken cancellationToken)
    {
        var ended = await _activityLogDbContext.EndedElevations(_dateTimeProvider.Now, cancellationToken);
        return await GetElevationHistoryQuery.Fields.ReadOptions(
            ended.AsHistoryRows(_waydDbContext), request.Field!, request.Search, request.Limit, cancellationToken);
    }
}
