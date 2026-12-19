using Mapster;
using Wayd.Common.Application.Persistence;
using Wayd.Common.Application.Scoring.ScoringModels.Dtos;

namespace Wayd.Common.Application.Scoring.ScoringModels.Queries;

/// <summary>
/// Gets one version of a scoring model by the version's id, with its family's identity: any version, the draft and
/// superseded ones included.
/// </summary>
public sealed record GetScoringModelVersionQuery(Guid Id) : IQuery<ScoringModelDetailsDto?>;

public sealed class GetScoringModelVersionQueryHandler(IWaydDbContext waydDbContext)
    : IQueryHandler<GetScoringModelVersionQuery, ScoringModelDetailsDto?>
{
    private readonly IWaydDbContext _waydDbContext = waydDbContext;

    public async Task<ScoringModelDetailsDto?> Handle(GetScoringModelVersionQuery request, CancellationToken cancellationToken) =>
        await _waydDbContext.ScoringModels
            .Where(v => v.Id == request.Id)
            .ProjectToType<ScoringModelDetailsDto>()
            .FirstOrDefaultAsync(cancellationToken);
}
