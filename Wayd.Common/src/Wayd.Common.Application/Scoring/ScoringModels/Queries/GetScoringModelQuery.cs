using System.Linq.Expressions;
using Wayd.Common.Application.Models;
using Wayd.Common.Application.Scoring.ScoringModels.Dtos;
using Wayd.Common.Domain.Scoring;
using Mapster;
using Wayd.Common.Application.Persistence;

namespace Wayd.Common.Application.Scoring.ScoringModels.Queries;

/// <summary>
/// Gets a scoring model by its family's id or key, shown by its current version, or its draft until one is
/// activated.
/// </summary>
public sealed record GetScoringModelQuery : IQuery<ScoringModelDetailsDto?>
{
    public GetScoringModelQuery(IdOrKey idOrKey)
    {
        IdOrKeyFilter = idOrKey.CreateFilter<ScoringModelFamily>();
    }

    public Expression<Func<ScoringModelFamily, bool>> IdOrKeyFilter { get; }
}

public sealed class GetScoringModelQueryHandler(IWaydDbContext waydDbContext)
    : IQueryHandler<GetScoringModelQuery, ScoringModelDetailsDto?>
{
    private readonly IWaydDbContext _waydDbContext = waydDbContext;

    public async Task<ScoringModelDetailsDto?> Handle(GetScoringModelQuery request, CancellationToken cancellationToken)
    {
        var family = _waydDbContext.ScoringModelFamilies.Where(request.IdOrKeyFilter);

        // No Include() — ProjectToType compiles child collections into the SQL projection,
        // and child ordering is handled in the DTO mapping config. Includes would be ignored
        // by the projection and only emit redundant joins.
        return await _waydDbContext.ScoringModels
            .Where(ScoringModel.PresentsFamily)
            .Where(v => family.Any(f => f.Id == v.FamilyId))
            .ProjectToType<ScoringModelDetailsDto>()
            .FirstOrDefaultAsync(cancellationToken);
    }
}
