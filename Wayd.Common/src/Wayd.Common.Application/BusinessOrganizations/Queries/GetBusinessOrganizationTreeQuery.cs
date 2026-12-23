using Wayd.Common.Application.BusinessOrganizations.Dtos;
using Wayd.Common.Application.Persistence;
using Wayd.Common.Domain.BusinessOrganizations;

namespace Wayd.Common.Application.BusinessOrganizations.Queries;

/// <summary>Reads the tree of business organizations as it was, is or will be on a day.</summary>
/// <param name="AsAt">The day; null for today in the system time zone.</param>
public sealed record GetBusinessOrganizationTreeQuery(LocalDate? AsAt) : IQuery<BusinessOrganizationTreeDto>;

public sealed class GetBusinessOrganizationTreeQueryHandler(IBusinessOrganizationsDbContext dbContext, ISystemCalendar systemCalendar)
    : IQueryHandler<GetBusinessOrganizationTreeQuery, BusinessOrganizationTreeDto>
{
    private readonly IBusinessOrganizationsDbContext _dbContext = dbContext;
    private readonly ISystemCalendar _systemCalendar = systemCalendar;

    public async Task<BusinessOrganizationTreeDto> Handle(GetBusinessOrganizationTreeQuery request, CancellationToken cancellationToken)
    {
        var asAt = request.AsAt ?? await _systemCalendar.Today(cancellationToken);
        var tree = await _dbContext.ReadTree(cancellationToken);
        var labels = await _dbContext.ReadLabelNames(cancellationToken);

        var childrenOf = tree.ChildrenByParentOn(asAt);

        List<BusinessOrganizationTreeNodeDto> nodes = [];
        if (tree.Organizations.FirstOrDefault(o => o.IsRoot) is { } root)
            AddWithDescendants(root, parentId: null, level: 1);

        return new BusinessOrganizationTreeDto(asAt, BusinessOrganizationTree.MaxLevels, nodes);

        void AddWithDescendants(BusinessOrganization organization, Guid? parentId, int level)
        {
            nodes.Add(new BusinessOrganizationTreeNodeDto(
                organization.Id, organization.Key, organization.Code, organization.Name, labels.LabelOf(organization), parentId, level));

            foreach (var child in childrenOf[organization.Id])
                AddWithDescendants(child, organization.Id, level + 1);
        }
    }
}
