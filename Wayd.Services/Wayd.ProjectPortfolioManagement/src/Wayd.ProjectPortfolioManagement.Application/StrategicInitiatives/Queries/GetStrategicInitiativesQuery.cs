using Wayd.Common.Application.Models;
using Wayd.ProjectPortfolioManagement.Application.StrategicInitiatives.Dtos;
using Wayd.ProjectPortfolioManagement.Domain.Enums;

namespace Wayd.ProjectPortfolioManagement.Application.StrategicInitiatives.Queries;

/// <summary>
/// Lists strategic initiatives, optionally narrowed by status and portfolio.
/// </summary>
/// <param name="StatusFilter">The statuses to include; null or empty includes every status.</param>
/// <param name="PortfolioIdOrKey">The portfolio whose initiatives to list; null lists every portfolio's.</param>
public sealed record GetStrategicInitiativesQuery(StrategicInitiativeStatus[]? StatusFilter = null, IdOrKey? PortfolioIdOrKey = null) : IQuery<List<StrategicInitiativeListDto>>;

public sealed class GetStrategicInitiativesQueryHandler(IProjectPortfolioManagementDbContext projectPortfolioManagementDbContext)
    : IQueryHandler<GetStrategicInitiativesQuery, List<StrategicInitiativeListDto>>
{
    private readonly IProjectPortfolioManagementDbContext _projectPortfolioManagementDbContext = projectPortfolioManagementDbContext;

    public async Task<List<StrategicInitiativeListDto>> Handle(GetStrategicInitiativesQuery request, CancellationToken cancellationToken)
    {
        var query = _projectPortfolioManagementDbContext.StrategicInitiatives.AsQueryable();

        if (request.StatusFilter is { Length: > 0 })
        {
            query = query.Where(si => request.StatusFilter.Contains(si.Status));
        }

        if (request.PortfolioIdOrKey is not null)
        {
            // TODO: make this reusable
            Guid? portfolioId = request.PortfolioIdOrKey.IsId
                ? request.PortfolioIdOrKey.AsId
                : await _projectPortfolioManagementDbContext.Portfolios
                    .Where(p => p.Key == request.PortfolioIdOrKey.AsKey)
                    .Select(p => (Guid?)p.Id)
                    .FirstOrDefaultAsync(cancellationToken);

            if (portfolioId is null)
            {
                return [];
            }

            query = query.Where(pp => pp.PortfolioId == portfolioId);
        }

        // Stable, so an MCP caller's offset slices the same list on every call.
        return await query.OrderBy(si => si.Key).ProjectToType<StrategicInitiativeListDto>().ToListAsync(cancellationToken);
    }
}
