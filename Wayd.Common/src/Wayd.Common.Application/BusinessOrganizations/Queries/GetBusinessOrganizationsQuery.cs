using Wayd.Common.Application.BusinessOrganizations.Dtos;
using Wayd.Common.Application.Persistence;
using Wayd.Common.Domain.BusinessOrganizations;

namespace Wayd.Common.Application.BusinessOrganizations.Queries;

/// <summary>Lists the business organizations by name, as they stand today.</summary>
/// <param name="IncludeEnded">Include the ones that have ended. Planned ones are always listed.</param>
public sealed record GetBusinessOrganizationsQuery(bool IncludeEnded) : IQuery<List<BusinessOrganizationListDto>>;

public sealed class GetBusinessOrganizationsQueryHandler(IBusinessOrganizationsDbContext dbContext, ISystemCalendar systemCalendar)
    : IQueryHandler<GetBusinessOrganizationsQuery, List<BusinessOrganizationListDto>>
{
    private readonly IBusinessOrganizationsDbContext _dbContext = dbContext;
    private readonly ISystemCalendar _systemCalendar = systemCalendar;

    public async Task<List<BusinessOrganizationListDto>> Handle(GetBusinessOrganizationsQuery request, CancellationToken cancellationToken)
    {
        var today = await _systemCalendar.Today(cancellationToken);
        var tree = await _dbContext.ReadTree(cancellationToken);
        var labels = await _dbContext.ReadLabelNames(cancellationToken);

        return [.. tree.Organizations
            .Where(o => request.IncludeEnded || o.StateOn(today) != BusinessOrganizationState.Ended)
            .OrderBy(o => o.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(o => o.Key)
            .Select(o => new BusinessOrganizationListDto
            {
                Id = o.Id,
                Key = o.Key,
                Code = o.Code,
                Name = o.Name,
                LevelLabel = labels.LabelOf(o),
                IsRoot = o.IsRoot,
                State = o.StateOn(today),
                Parent = tree.ParentOn(o, today) is { } parent ? BusinessOrganizationReferenceDto.From(parent) : null,
                StartsOn = o.StartsOn,
                EndsOn = o.EndsOn,
            })];
    }
}
