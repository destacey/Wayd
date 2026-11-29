using Wayd.Common.Application.Search;
using Wayd.Common.Application.Search.Dtos;
using Wayd.Common.Domain.Authorization;
using Wayd.Common.Domain.Employees;
using Wayd.Common.Domain.Enums.Organization;

namespace Wayd.Organization.Application.Search;

/// <summary>Searches teams and employees for global search, each only for a caller who may view it.</summary>
public sealed class SearchOrganizationForGlobalSearchQueryHandler(IOrganizationDbContext organizationDbContext, ICurrentPrincipal currentPrincipal)
    : IQueryHandler<SearchOrganizationForGlobalSearchQuery, ServiceSearchResponse>
{
    private readonly IOrganizationDbContext _organizationDbContext = organizationDbContext;
    private readonly ICurrentPrincipal _currentPrincipal = currentPrincipal;

    /// <summary>Returns a category for each kind of record the caller may view.</summary>
    public async Task<ServiceSearchResponse> Handle(SearchOrganizationForGlobalSearchQuery request, CancellationToken cancellationToken)
    {
        var term = request.Request.SearchTerm;
        var max = request.Request.MaxResultsPerCategory;
        var categories = new List<GlobalSearchCategoryDto>();

        if (await _currentPrincipal.CanSearch(ApplicationResource.Teams, cancellationToken))
            categories.Add(await SearchTeams(term, max, cancellationToken));

        if (await _currentPrincipal.CanSearch(ApplicationResource.Employees, cancellationToken))
            categories.Add(await SearchEmployees(term, max, cancellationToken));

        return new ServiceSearchResponse { Categories = categories };
    }

    /// <summary>Teams and teams of teams alike, through <c>BaseTeams</c>.</summary>
    private async Task<GlobalSearchCategoryDto> SearchTeams(string term, int max, CancellationToken cancellationToken)
    {
        var teamQuery = _organizationDbContext.BaseTeams
            .Where(t => !t.IsDeleted && t.IsActive)
            .Where(t => t.Name.Contains(term) || ((string)t.Code).Contains(term));

        var teamCount = await teamQuery.CountAsync(cancellationToken);
        var teams = await teamQuery
            .OrderBy(t => t.Name)
            .Select(t => new GlobalSearchResultItemDto
            {
                Title = t.Name,
                Subtitle = null,
                Key = ((string)t.Code),
                EntityType = t.Type == TeamType.TeamOfTeams ? nameof(TeamOfTeams) : nameof(Team),
                AuxKey = t.Key.ToString()
            })
            .Take(max)
            .ToListAsync(cancellationToken);

        return new GlobalSearchCategoryDto
        {
            Name = "Teams",
            Slug = "teams",
            Items = teams,
            TotalCount = teamCount
        };
    }

    private async Task<GlobalSearchCategoryDto> SearchEmployees(string term, int max, CancellationToken cancellationToken)
    {
        var employeeQuery = _organizationDbContext.Employees
            .Where(e => !e.IsDeleted && e.IsActive)
            .Where(e => e.Name.FirstName.Contains(term)
                || e.Name.LastName.Contains(term));

        var employeeCount = await employeeQuery.CountAsync(cancellationToken);
        var employees = await employeeQuery
            .OrderBy(e => e.Name.LastName)
            .ThenBy(e => e.Name.FirstName)
            .Select(e => new GlobalSearchResultItemDto
            {
                Title = e.Name.FirstName + " " + e.Name.LastName,
                Subtitle = null,
                Key = e.Key.ToString(),
                EntityType = nameof(Employee)
            })
            .Take(max)
            .ToListAsync(cancellationToken);

        return new GlobalSearchCategoryDto
        {
            Name = "Employees",
            Slug = "employees",
            Items = employees,
            TotalCount = employeeCount
        };
    }
}
