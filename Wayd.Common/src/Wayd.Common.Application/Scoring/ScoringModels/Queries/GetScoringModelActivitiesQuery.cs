using System.Linq.Expressions;
using Wayd.Common.Application.Activities;
using Wayd.Common.Application.Activities.Dtos;
using Wayd.Common.Application.Models;
using Wayd.Common.Application.Persistence;
using Wayd.Common.Domain.Scoring;

namespace Wayd.Common.Application.Scoring.ScoringModels.Queries;

/// <summary>
/// Retrieves activity history for a scoring model, newest first: its family's and every version's.
/// </summary>
public sealed record GetScoringModelActivitiesQuery : IQuery<Result<PagedResponse<ActivityLogDto>?>>, IPagedQuery
{
    public GetScoringModelActivitiesQuery(IdOrKey idOrKey, PageRequest paging)
    {
        IdOrKeyFilter = idOrKey.CreateFilter<ScoringModelFamily>();
        Paging = paging;
    }

    public Expression<Func<ScoringModelFamily, bool>> IdOrKeyFilter { get; }
    public PageRequest Paging { get; }
}

/// <summary>Bounds the page a caller may ask for.</summary>
public sealed class GetScoringModelActivitiesQueryValidator : PagedQueryValidator<GetScoringModelActivitiesQuery>;

public sealed class GetScoringModelActivitiesQueryHandler(
    IWaydDbContext waydDbContext,
    IActivityLogReader activityLogReader)
    : IQueryHandler<GetScoringModelActivitiesQuery, Result<PagedResponse<ActivityLogDto>?>>
{
    private readonly IWaydDbContext _waydDbContext = waydDbContext;
    private readonly IActivityLogReader _activityLogReader = activityLogReader;

    public async Task<Result<PagedResponse<ActivityLogDto>?>> Handle(
        GetScoringModelActivitiesQuery request, CancellationToken cancellationToken)
    {
        var family = await _waydDbContext.ScoringModelFamilies
            .Where(request.IdOrKeyFilter)
            .Select(f => new { f.Id, VersionIds = f.Versions.Select(v => v.Id).ToList() })
            .FirstOrDefaultAsync(cancellationToken);

        if (family is null)
        {
            return Result.Success<PagedResponse<ActivityLogDto>?>(null);
        }

        // Versions that have been deleted leave entries behind under ids no version holds any more; they belonged
        // to a draft that never scored anything, so the family's history is complete without them.
        var activities = await _activityLogReader.ReadWithParts(
            family.Id,
            aggregateType: "ScoringModelFamily",
            partType: "ScoringModel",
            partIds: family.VersionIds,
            paging: request.Paging,
            cancellationToken: cancellationToken);

        return Result.Success<PagedResponse<ActivityLogDto>?>(activities);
    }
}
