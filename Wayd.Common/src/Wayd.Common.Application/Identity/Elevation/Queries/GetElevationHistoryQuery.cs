using Wayd.Common.Application.Identity.Elevation.Dtos;
using Wayd.Common.Application.Persistence;
using Wayd.Common.Domain.Authorization;

namespace Wayd.Common.Application.Identity.Elevation.Queries;

/// <summary>One page of everyone's admin access that has ended, the last started first.</summary>
/// <param name="Paging">The page to read.</param>
/// <param name="UserId">Keeps only this user's; null for everyone's.</param>
/// <param name="Area">Keeps only those that covered this area, whether from the start or added later; null for any.</param>
/// <param name="From">Keeps only those started at or after this moment; null for no lower bound.</param>
/// <param name="To">Keeps only those started before this moment; null for no upper bound.</param>
public sealed record GetElevationHistoryQuery(
    PageRequest Paging,
    Guid? UserId = null,
    ElevationArea? Area = null,
    Instant? From = null,
    Instant? To = null) : IQuery<Result<PagedResponse<RecordedElevationDto>>>, IPagedQuery;

/// <summary>Bounds the page and the area a caller may ask for.</summary>
public sealed class GetElevationHistoryQueryValidator : PagedQueryValidator<GetElevationHistoryQuery>
{
    public GetElevationHistoryQueryValidator()
    {
        RuleFor(q => q.Area).IsInEnum();
    }
}

public sealed class GetElevationHistoryQueryHandler(
    IActivityLogDbContext activityLogDbContext,
    IWaydDbContext waydDbContext,
    IDateTimeProvider dateTimeProvider)
    : IQueryHandler<GetElevationHistoryQuery, Result<PagedResponse<RecordedElevationDto>>>
{
    private readonly IActivityLogDbContext _activityLogDbContext = activityLogDbContext;
    private readonly IWaydDbContext _waydDbContext = waydDbContext;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;

    public async Task<Result<PagedResponse<RecordedElevationDto>>> Handle(GetElevationHistoryQuery request, CancellationToken cancellationToken)
    {
        var now = _dateTimeProvider.Now;
        var paging = request.Paging;

        // Whether a recent one has ended depends on later entries, which a page's query cannot follow. Those known to
        // have ended are let in, not those still on left out: one saved since this read would be in neither list.
        var endedRecently = (await _activityLogDbContext.ReadRecent(now, cancellationToken))
            .Where(e => e.Ending is not null)
            .Select(e => e.Id)
            .ToList();
        var recentSince = now - ElevationLog.Longest;
        var started = _activityLogDbContext.StartedElevations()
            .Where(s => s.Timestamp <= recentSince || endedRecently.Contains(s.Id));

        if (request.UserId is { } userId)
            started = started.Where(s => s.AggregateId == userId);
        if (request.From is { } from)
            started = started.Where(s => s.Timestamp >= from);
        if (request.To is { } to)
            started = started.Where(s => s.Timestamp < to);
        if (request.Area is { } area)
            started = await started.Covering(area, _activityLogDbContext, cancellationToken);

        var totalCount = await started.CountAsync(cancellationToken);
        var page = await started
            .OrderByDescending(s => s.Timestamp)
            .ThenByDescending(s => s.Ordinal)
            .ThenByDescending(s => s.Id)
            .Skip(paging.Skip)
            .Take(paging.PageSize)
            .ToListAsync(cancellationToken);

        var elevations = await _activityLogDbContext.Read(page, now, cancellationToken);
        return new PagedResponse<RecordedElevationDto>(
            await _waydDbContext.WithPeople(elevations, cancellationToken), totalCount, paging.Page, paging.PageSize);
    }
}
