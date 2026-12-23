using Wayd.Common.Application.Activities;
using Wayd.Common.Application.Activities.Dtos;
using Wayd.Common.Application.Dtos;
using Wayd.Common.Application.Persistence;
using Wayd.Common.Domain.BusinessOrganizations;

namespace Wayd.Common.Application.BusinessOrganizations.Queries;

/// <summary>
/// Reads a business organization's activity, newest first, with the changes to other organizations that gained it, lost
/// it or left it as their parent. Null when none has the id or key.
/// </summary>
/// <param name="IdOrKey">The organization's id or key.</param>
/// <param name="Paging">The page of entries to return.</param>
public sealed record GetBusinessOrganizationActivitiesQuery(IdOrKey IdOrKey, PageRequest Paging)
    : IQuery<Result<PagedResponse<ActivityLogDto>?>>, IPagedQuery;

/// <summary>Bounds the page a caller may ask for.</summary>
public sealed class GetBusinessOrganizationActivitiesQueryValidator : PagedQueryValidator<GetBusinessOrganizationActivitiesQuery>;

public sealed class GetBusinessOrganizationActivitiesQueryHandler(
    IBusinessOrganizationsDbContext dbContext,
    IActivityLogReader activityLogReader)
    : IQueryHandler<GetBusinessOrganizationActivitiesQuery, Result<PagedResponse<ActivityLogDto>?>>
{
    private readonly IBusinessOrganizationsDbContext _dbContext = dbContext;
    private readonly IActivityLogReader _activityLogReader = activityLogReader;

    public async Task<Result<PagedResponse<ActivityLogDto>?>> Handle(
        GetBusinessOrganizationActivitiesQuery request, CancellationToken cancellationToken)
    {
        var organizationId = await _dbContext.BusinessOrganizations
            .Where(request.IdOrKey.CreateFilter<BusinessOrganization>())
            .Select(o => (Guid?)o.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (organizationId is null)
            return Result.Success<PagedResponse<ActivityLogDto>?>(null);

        var activities = await _activityLogReader.Read(
            organizationId.Value,
            aggregateType: nameof(BusinessOrganization),
            paging: request.Paging,
            cancellationToken: cancellationToken);

        return Result.Success<PagedResponse<ActivityLogDto>?>(await ResolveRaisedOn(activities, cancellationToken));
    }

    /// <summary>Names the organization each related entry was raised on. One since deleted is left unnamed.</summary>
    private async Task<PagedResponse<ActivityLogDto>> ResolveRaisedOn(PagedResponse<ActivityLogDto> activities, CancellationToken cancellationToken)
    {
        var ids = activities.Items.Where(IsAnotherOrganizations).Select(a => a.AggregateId).Distinct().ToList();
        if (ids.Count == 0)
            return activities;

        var organizations = await _dbContext.BusinessOrganizations
            .Where(o => ids.Contains(o.Id))
            .Select(o => new { o.Id, o.Key, o.Name })
            .ToDictionaryAsync(o => o.Id, cancellationToken);

        return activities with
        {
            Items = [.. activities.Items.Select(a => IsAnotherOrganizations(a) && organizations.TryGetValue(a.AggregateId, out var organization)
                ? a with { RaisedOn = NavigationDto.Create(organization.Id, organization.Key, organization.Name) }
                : a)],
        };
    }

    private static bool IsAnotherOrganizations(ActivityLogDto activity) =>
        activity.IsRelated && activity.AggregateType == nameof(BusinessOrganization);
}
