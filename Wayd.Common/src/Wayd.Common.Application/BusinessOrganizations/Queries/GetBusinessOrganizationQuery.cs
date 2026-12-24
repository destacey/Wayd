using Wayd.Common.Application.BusinessOrganizations.Dtos;
using Wayd.Common.Application.Persistence;
using Wayd.Common.Domain.BusinessOrganizations;

namespace Wayd.Common.Application.BusinessOrganizations.Queries;

/// <summary>Reads one business organization in full. Null when none has the id or key.</summary>
/// <param name="IdOrKey">The organization's id or key.</param>
public sealed record GetBusinessOrganizationQuery(IdOrKey IdOrKey) : IQuery<BusinessOrganizationDetailsDto?>;

public sealed class GetBusinessOrganizationQueryHandler(IBusinessOrganizationsDbContext dbContext, ISystemCalendar systemCalendar)
    : IQueryHandler<GetBusinessOrganizationQuery, BusinessOrganizationDetailsDto?>
{
    private readonly IBusinessOrganizationsDbContext _dbContext = dbContext;
    private readonly ISystemCalendar _systemCalendar = systemCalendar;

    public async Task<BusinessOrganizationDetailsDto?> Handle(GetBusinessOrganizationQuery request, CancellationToken cancellationToken)
    {
        var tree = await _dbContext.ReadTree(cancellationToken);
        var organization = tree.Organizations.FirstOrDefault(request.IdOrKey.CreateFilterDelegate<BusinessOrganization>());
        if (organization is null)
            return null;

        var today = await _systemCalendar.Today(cancellationToken);
        var labels = await _dbContext.ReadLabelNames(cancellationToken);
        var state = organization.StateOn(today);
        var ancestors = tree.AncestorsOn(organization, today);
        var ownsRecords = await _dbContext.RecordOwnerships
            .AnyAsync(o => o.Periods.Any(p => p.OrganizationId == organization.Id), cancellationToken);

        return new BusinessOrganizationDetailsDto
        {
            Id = organization.Id,
            Key = organization.Key,
            Code = organization.Code,
            Name = organization.Name,
            Description = organization.Description,
            LevelLabelId = organization.LevelLabelId,
            LevelLabel = labels.LabelOf(organization),
            IsRoot = organization.IsRoot,
            State = state,
            Level = state == BusinessOrganizationState.Active ? ancestors.Count + 1 : null,
            StartsOn = organization.StartsOn,
            EndsOn = organization.EndsOn,
            Ancestors = [.. ancestors.Select(BusinessOrganizationReferenceDto.From)],
            Children = [.. tree.ChildrenOn(organization, today).Select(BusinessOrganizationReferenceDto.From)],
            ParentPeriods = [.. organization.ParentPeriods.Select(p =>
                new BusinessOrganizationParentPeriodDto(p.Id, BusinessOrganizationReferenceDto.From(tree.Find(p.ParentId)!), p.DateRange.Start, p.DateRange.End))],
            CanBeDeleted = !organization.IsRoot && !tree.IsParentOfAny(organization.Id) && !ownsRecords,
        };
    }
}
