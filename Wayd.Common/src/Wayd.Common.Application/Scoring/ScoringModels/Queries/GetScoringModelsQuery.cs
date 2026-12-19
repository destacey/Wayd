using Wayd.Common.Application.Scoring.ScoringModels.Dtos;
using Mapster;
using Wayd.Common.Application.Persistence;
using Wayd.Common.Domain.Scoring;
using Wayd.Common.Domain.Scoring.Enums;

namespace Wayd.Common.Application.Scoring.ScoringModels.Queries;

/// <summary>
/// Lists scoring models, each shown by its current version, or its draft until one is activated.
/// </summary>
/// <param name="StateFilter">Only models in this state, as users see it; null for every model.</param>
public sealed record GetScoringModelsQuery(ScoringModelState? StateFilter = null) : IQuery<List<ScoringModelListDto>>;

public sealed class GetScoringModelsQueryHandler(IWaydDbContext waydDbContext)
    : IQueryHandler<GetScoringModelsQuery, List<ScoringModelListDto>>
{
    private readonly IWaydDbContext _waydDbContext = waydDbContext;

    public async Task<List<ScoringModelListDto>> Handle(GetScoringModelsQuery request, CancellationToken cancellationToken)
    {
        var families = _waydDbContext.ScoringModelFamilies.AsQueryable();

        if (request.StateFilter is { } state)
        {
            families = families.Where(ScoringModelFamily.InModelState(state));
        }

        return await _waydDbContext.ScoringModels
            .Where(ScoringModel.PresentsFamily)
            .Where(v => families.Any(f => f.Id == v.FamilyId))
            .OrderBy(v => v.Family!.Key)
            .ProjectToType<ScoringModelListDto>()
            .ToListAsync(cancellationToken);
    }
}
