using Wayd.Common.Application.BusinessOrganizations.Dtos;
using Wayd.Common.Application.Persistence;

namespace Wayd.Common.Application.BusinessOrganizations.Queries;

/// <summary>Lists the organization types in order, each with how many organizations have it.</summary>
/// <param name="IncludeInactive">Include types no longer offered.</param>
public sealed record GetBusinessOrganizationTypesQuery(bool IncludeInactive) : IQuery<List<BusinessOrganizationTypeDto>>;

public sealed class GetBusinessOrganizationTypesQueryHandler(IBusinessOrganizationsDbContext dbContext)
    : IQueryHandler<GetBusinessOrganizationTypesQuery, List<BusinessOrganizationTypeDto>>
{
    private readonly IBusinessOrganizationsDbContext _dbContext = dbContext;

    public async Task<List<BusinessOrganizationTypeDto>> Handle(GetBusinessOrganizationTypesQuery request, CancellationToken cancellationToken)
    {
        var types = _dbContext.BusinessOrganizationTypes.AsQueryable();
        if (!request.IncludeInactive)
            types = types.Where(l => l.IsActive);

        return await types
            .OrderBy(l => l.Order)
            .ThenBy(l => l.Name)
            .ThenBy(l => l.Id)
            .Select(l => new BusinessOrganizationTypeDto(
                l.Id,
                l.Name,
                l.Description,
                l.Order,
                l.IsActive,
                _dbContext.BusinessOrganizations.Count(o => o.TypeId == l.Id)))
            .ToListAsync(cancellationToken);
    }
}
