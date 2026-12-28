using Wayd.Common.Application.Identity.Elevation.Dtos;
using Wayd.Common.Application.Persistence;
using Wayd.Common.Domain.Authorization;

namespace Wayd.Common.Application.Identity.Elevation.Queries;

/// <summary>
/// A page of everyone's admin access that has ended, filtered and sorted by <see cref="Fields"/>, the last started
/// first by default.
/// </summary>
/// <param name="Paging">The page to read.</param>
/// <param name="Area">
/// Keeps only those that covered this area, whether from the start or added later; null for any. Not a field: an area
/// added later is in an entry of its own.
/// </param>
/// <param name="Filter">Which to return, by <see cref="Fields"/>; null for all of them.</param>
/// <param name="Sort">The order to return them in, by <see cref="Fields"/>; null for the default.</param>
public sealed record GetElevationHistoryQuery(
    PageRequest Paging,
    ElevationArea? Area = null,
    string? Filter = null,
    string? Sort = null) : IQuery<PagedResponse<RecordedElevationDto>>, IFilteredPagedQuery
{
    /// <summary>
    /// What a caller may filter and sort the history by, named as the grid's column ids. A person is matched by id and
    /// sorted by name, anyone without one after every name. The rest of an elevation is worked out after the page is read, so it is in neither.
    /// </summary>
    public static ListFieldMap<ElevationHistoryRow> Fields { get; } =
        ListFieldMap<ElevationHistoryRow>.Create("startedAt desc", r => r.Started.Id)
            .Map("startedAt", r => r.Started.Timestamp)
            .Map("person", r => r.Started.AggregateId, r => (r.IsNamed ? "0" : "1") + r.PersonLabel)
            .Options("person", rows => rows.Select(r => new ListFilterOptionRow<Guid>
            {
                Value = r.Started.AggregateId,
                Label = r.PersonLabel,
                Rank = r.IsNamed ? 0 : 1,
                Detail = null,
            }));
}

/// <summary>Bounds the page and the area a caller may ask for, and refuses a filter or sort the history cannot take.</summary>
public sealed class GetElevationHistoryQueryValidator : FilteredPagedQueryValidator<GetElevationHistoryQuery, ElevationHistoryRow>
{
    public GetElevationHistoryQueryValidator()
        : base(GetElevationHistoryQuery.Fields)
    {
        RuleFor(q => q.Area).IsInEnum();
    }
}

public sealed class GetElevationHistoryQueryHandler(
    IActivityLogDbContext activityLogDbContext,
    IWaydDbContext waydDbContext,
    IDateTimeProvider dateTimeProvider)
    : IQueryHandler<GetElevationHistoryQuery, PagedResponse<RecordedElevationDto>>
{
    private readonly IActivityLogDbContext _activityLogDbContext = activityLogDbContext;
    private readonly IWaydDbContext _waydDbContext = waydDbContext;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;

    public async Task<PagedResponse<RecordedElevationDto>> Handle(GetElevationHistoryQuery request, CancellationToken cancellationToken)
    {
        var now = _dateTimeProvider.Now;
        var paging = request.Paging;

        var ended = await _activityLogDbContext.EndedElevations(now, cancellationToken);
        if (request.Area is { } area)
            ended = await ended.Covering(area, _activityLogDbContext, cancellationToken);
        var rows = GetElevationHistoryQuery.Fields.ApplyFilter(ended.AsHistoryRows(_waydDbContext), request.Filter);

        var totalCount = await rows.CountAsync(cancellationToken);
        var page = await GetElevationHistoryQuery.Fields.ApplySort(rows, request.Sort)
            .Skip(paging.Skip)
            .Take(paging.PageSize)
            .Select(r => r.Started)
            .ToListAsync(cancellationToken);

        var elevations = await _activityLogDbContext.Read(page, now, cancellationToken);
        return new PagedResponse<RecordedElevationDto>(
            await _waydDbContext.WithPeople(elevations, cancellationToken), totalCount, paging.Page, paging.PageSize);
    }
}
