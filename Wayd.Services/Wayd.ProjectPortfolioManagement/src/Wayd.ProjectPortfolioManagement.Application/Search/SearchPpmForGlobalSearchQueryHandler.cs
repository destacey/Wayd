using Wayd.Common.Application.Search;
using Wayd.Common.Application.Search.Dtos;
using Wayd.Common.Domain.Authorization;
using Wayd.Common.Extensions;
using Wayd.ProjectPortfolioManagement.Domain.Models;
using Wayd.ProjectPortfolioManagement.Domain.Models.StrategicInitiatives;

namespace Wayd.ProjectPortfolioManagement.Application.Search;

/// <summary>
/// Searches projects, programs, portfolios and strategic initiatives for global search, each only for a caller who
/// may view it.
/// </summary>
public sealed class SearchPpmForGlobalSearchQueryHandler(IProjectPortfolioManagementDbContext ppmDbContext, ICurrentPrincipal currentPrincipal)
    : IQueryHandler<SearchPpmForGlobalSearchQuery, ServiceSearchResponse>
{
    private readonly IProjectPortfolioManagementDbContext _ppmDbContext = ppmDbContext;
    private readonly ICurrentPrincipal _currentPrincipal = currentPrincipal;

    /// <summary>Returns a category for each kind of record the caller may view.</summary>
    public async Task<ServiceSearchResponse> Handle(SearchPpmForGlobalSearchQuery request, CancellationToken cancellationToken)
    {
        var term = request.Request.SearchTerm;
        var max = request.Request.MaxResultsPerCategory;
        var categories = new List<GlobalSearchCategoryDto>();

        if (await _currentPrincipal.CanSearch(ApplicationResource.Projects, cancellationToken))
            categories.Add(await SearchProjects(term, max, cancellationToken));

        if (await _currentPrincipal.CanSearch(ApplicationResource.Programs, cancellationToken))
            categories.Add(await SearchPrograms(term, max, cancellationToken));

        if (await _currentPrincipal.CanSearch(ApplicationResource.ProjectPortfolios, cancellationToken))
            categories.Add(await SearchPortfolios(term, max, cancellationToken));

        if (await _currentPrincipal.CanSearch(ApplicationResource.StrategicInitiatives, cancellationToken))
            categories.Add(await SearchStrategicInitiatives(term, max, cancellationToken));

        return new ServiceSearchResponse { Categories = categories };
    }

    private async Task<GlobalSearchCategoryDto> SearchProjects(string term, int max, CancellationToken cancellationToken)
    {
        var projectQuery = _ppmDbContext.Projects
            .Where(p => p.Name.Contains(term) || ((string)p.Key).Contains(term));

        var projectCount = await projectQuery.CountAsync(cancellationToken);
        var projectData = await projectQuery
            .OrderBy(p => p.Name)
            .Select(p => new { p.Name, Key = (string)p.Key, p.Status })
            .Take(max)
            .ToListAsync(cancellationToken);

        return new GlobalSearchCategoryDto
        {
            Name = "Projects",
            Slug = "projects",
            Items = projectData.Select(p => new GlobalSearchResultItemDto
            {
                Title = p.Name,
                Subtitle = p.Status.GetDisplayName(),
                Key = p.Key,
                EntityType = nameof(Project)
            }).ToList(),
            TotalCount = projectCount
        };
    }

    private async Task<GlobalSearchCategoryDto> SearchPrograms(string term, int max, CancellationToken cancellationToken)
    {
        var programQuery = _ppmDbContext.Programs
            .Where(p => p.Name.Contains(term));

        var programCount = await programQuery.CountAsync(cancellationToken);
        var programData = await programQuery
            .OrderBy(p => p.Name)
            .Select(p => new { p.Name, p.Key, p.Status })
            .Take(max)
            .ToListAsync(cancellationToken);

        return new GlobalSearchCategoryDto
        {
            Name = "Programs",
            Slug = "programs",
            Items = programData.Select(p => new GlobalSearchResultItemDto
            {
                Title = p.Name,
                Subtitle = p.Status.GetDisplayName(),
                Key = p.Key.ToString(),
                EntityType = nameof(Wayd.ProjectPortfolioManagement.Domain.Models.Program)
            }).ToList(),
            TotalCount = programCount
        };
    }

    private async Task<GlobalSearchCategoryDto> SearchPortfolios(string term, int max, CancellationToken cancellationToken)
    {
        var portfolioQuery = _ppmDbContext.Portfolios
            .Where(p => p.Name.Contains(term));

        var portfolioCount = await portfolioQuery.CountAsync(cancellationToken);
        var portfolioData = await portfolioQuery
            .OrderBy(p => p.Name)
            .Select(p => new { p.Name, p.Key, p.Status })
            .Take(max)
            .ToListAsync(cancellationToken);

        return new GlobalSearchCategoryDto
        {
            Name = "Portfolios",
            Slug = "portfolios",
            Items = portfolioData.Select(p => new GlobalSearchResultItemDto
            {
                Title = p.Name,
                Subtitle = p.Status.GetDisplayName(),
                Key = p.Key.ToString(),
                EntityType = nameof(ProjectPortfolio)
            }).ToList(),
            TotalCount = portfolioCount
        };
    }

    private async Task<GlobalSearchCategoryDto> SearchStrategicInitiatives(string term, int max, CancellationToken cancellationToken)
    {
        var siQuery = _ppmDbContext.StrategicInitiatives
            .Where(si => si.Name.Contains(term));

        var siCount = await siQuery.CountAsync(cancellationToken);
        var siData = await siQuery
            .OrderBy(si => si.Name)
            .Select(si => new { si.Name, si.Key, si.Status })
            .Take(max)
            .ToListAsync(cancellationToken);

        return new GlobalSearchCategoryDto
        {
            Name = "Strategic Initiatives",
            Slug = "strategic-initiatives",
            Items = siData.Select(si => new GlobalSearchResultItemDto
            {
                Title = si.Name,
                Subtitle = si.Status.GetDisplayName(),
                Key = si.Key.ToString(),
                EntityType = nameof(StrategicInitiative)
            }).ToList(),
            TotalCount = siCount
        };
    }
}
