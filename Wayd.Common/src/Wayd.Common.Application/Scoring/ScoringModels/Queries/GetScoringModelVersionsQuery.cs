using Mapster;
using System.Linq.Expressions;
using Wayd.Common.Application.Persistence;
using Wayd.Common.Application.Scoring.ScoringModels.Dtos;
using Wayd.Common.Domain.Scoring;

namespace Wayd.Common.Application.Scoring.ScoringModels.Queries;

/// <summary>
/// Gets every version of a scoring model, newest first, by its family's id or key; null when there is no such model.
/// </summary>
public sealed record GetScoringModelVersionsQuery : IQuery<List<ScoringModelVersionListDto>?>
{
    public GetScoringModelVersionsQuery(IdOrKey idOrKey)
    {
        IdOrKeyFilter = idOrKey.CreateFilter<ScoringModelFamily>();
    }

    public Expression<Func<ScoringModelFamily, bool>> IdOrKeyFilter { get; }
}

public sealed class GetScoringModelVersionsQueryHandler(IWaydDbContext waydDbContext)
    : IQueryHandler<GetScoringModelVersionsQuery, List<ScoringModelVersionListDto>?>
{
    private readonly IWaydDbContext _waydDbContext = waydDbContext;

    public async Task<List<ScoringModelVersionListDto>?> Handle(GetScoringModelVersionsQuery request, CancellationToken cancellationToken)
    {
        var familyId = await _waydDbContext.ScoringModelFamilies
            .Where(request.IdOrKeyFilter)
            .Select(f => (Guid?)f.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (familyId is null)
        {
            return null;
        }

        return await _waydDbContext.ScoringModels
            .Where(v => v.FamilyId == familyId)
            .OrderByDescending(v => v.Version)
            .ProjectToType<ScoringModelVersionListDto>()
            .ToListAsync(cancellationToken);
    }
}
