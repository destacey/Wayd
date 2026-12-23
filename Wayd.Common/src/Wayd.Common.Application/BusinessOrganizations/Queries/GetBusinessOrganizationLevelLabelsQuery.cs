using Wayd.Common.Application.BusinessOrganizations.Dtos;
using Wayd.Common.Application.Persistence;

namespace Wayd.Common.Application.BusinessOrganizations.Queries;

/// <summary>Lists the level labels in order, each with how many organizations have it.</summary>
/// <param name="IncludeInactive">Include labels no longer offered.</param>
public sealed record GetBusinessOrganizationLevelLabelsQuery(bool IncludeInactive) : IQuery<List<BusinessOrganizationLevelLabelDto>>;

public sealed class GetBusinessOrganizationLevelLabelsQueryHandler(IBusinessOrganizationsDbContext dbContext)
    : IQueryHandler<GetBusinessOrganizationLevelLabelsQuery, List<BusinessOrganizationLevelLabelDto>>
{
    private readonly IBusinessOrganizationsDbContext _dbContext = dbContext;

    public async Task<List<BusinessOrganizationLevelLabelDto>> Handle(GetBusinessOrganizationLevelLabelsQuery request, CancellationToken cancellationToken)
    {
        var labels = _dbContext.BusinessOrganizationLevelLabels.AsQueryable();
        if (!request.IncludeInactive)
            labels = labels.Where(l => l.IsActive);

        return await labels
            .OrderBy(l => l.Order)
            .ThenBy(l => l.Name)
            .ThenBy(l => l.Id)
            .Select(l => new BusinessOrganizationLevelLabelDto(
                l.Id,
                l.Name,
                l.Description,
                l.Order,
                l.IsActive,
                _dbContext.BusinessOrganizations.Count(o => o.LevelLabelId == l.Id)))
            .ToListAsync(cancellationToken);
    }
}
