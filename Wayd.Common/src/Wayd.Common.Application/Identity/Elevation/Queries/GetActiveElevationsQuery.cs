using Wayd.Common.Application.Identity.Elevation.Dtos;
using Wayd.Common.Application.Persistence;

namespace Wayd.Common.Application.Identity.Elevation.Queries;

/// <summary>Everyone's admin access that is on now, the first to end first.</summary>
public sealed record GetActiveElevationsQuery : IQuery<IReadOnlyList<RecordedElevationDto>>;

public sealed class GetActiveElevationsQueryHandler(
    IActivityLogDbContext activityLogDbContext,
    IWaydDbContext waydDbContext,
    IDateTimeProvider dateTimeProvider)
    : IQueryHandler<GetActiveElevationsQuery, IReadOnlyList<RecordedElevationDto>>
{
    private readonly IActivityLogDbContext _activityLogDbContext = activityLogDbContext;
    private readonly IWaydDbContext _waydDbContext = waydDbContext;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;

    public async Task<IReadOnlyList<RecordedElevationDto>> Handle(GetActiveElevationsQuery request, CancellationToken cancellationToken)
    {
        var recent = await _activityLogDbContext.ReadRecent(_dateTimeProvider.Now, cancellationToken);
        return await _waydDbContext.WithPeople(
            [.. recent.Where(e => e.Ending is null).OrderBy(e => e.EndsAt).ThenBy(e => e.Id)], cancellationToken);
    }
}
