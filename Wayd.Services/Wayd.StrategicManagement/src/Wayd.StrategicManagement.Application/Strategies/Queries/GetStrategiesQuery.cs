using Wayd.StrategicManagement.Application.Strategies.Dtos;
using Wayd.StrategicManagement.Domain.Enums;

namespace Wayd.StrategicManagement.Application.Strategies.Queries;

/// <summary>
/// Lists strategies in the given status, or every strategy when no status is given.
/// </summary>
public sealed record GetStrategiesQuery(StrategyStatus? StatusFilter) : IQuery<List<StrategyListDto>>;

public sealed class GetStrategysQueryHandler(IStrategicManagementDbContext strategicManagementDbContext) : IQueryHandler<GetStrategiesQuery, List<StrategyListDto>>
{
    private readonly IStrategicManagementDbContext _strategicManagementDbContext = strategicManagementDbContext;

    public async Task<List<StrategyListDto>> Handle(GetStrategiesQuery request, CancellationToken cancellationToken)
    {
        var query = _strategicManagementDbContext.Strategies.AsQueryable();

        if (request.StatusFilter.HasValue)
        {
            query = query.Where(st => st.Status == request.StatusFilter.Value);
        }

        return await query.ProjectToType<StrategyListDto>().ToListAsync(cancellationToken);
    }
}
