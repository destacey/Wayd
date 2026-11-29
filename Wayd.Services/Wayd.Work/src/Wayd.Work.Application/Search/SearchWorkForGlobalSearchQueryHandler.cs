using Wayd.Common.Application.Search;
using Wayd.Common.Application.Search.Dtos;
using Wayd.Common.Domain.Authorization;
using Wayd.Work.Application.Persistence;

namespace Wayd.Work.Application.Search;

/// <summary>Searches work items and workspaces for global search, each only for a caller who may view it.</summary>
public sealed class SearchWorkForGlobalSearchQueryHandler(IWorkDbContext workDbContext, ICurrentPrincipal currentPrincipal)
    : IQueryHandler<SearchWorkForGlobalSearchQuery, ServiceSearchResponse>
{
    private readonly IWorkDbContext _workDbContext = workDbContext;
    private readonly ICurrentPrincipal _currentPrincipal = currentPrincipal;

    /// <summary>Returns a category for each kind of record the caller may view.</summary>
    public async Task<ServiceSearchResponse> Handle(SearchWorkForGlobalSearchQuery request, CancellationToken cancellationToken)
    {
        var term = request.Request.SearchTerm;
        var max = request.Request.MaxResultsPerCategory;
        var categories = new List<GlobalSearchCategoryDto>();

        if (await _currentPrincipal.CanSearch(ApplicationResource.WorkItems, cancellationToken))
            categories.Add(await SearchWorkItems(term, max, cancellationToken));

        if (await _currentPrincipal.CanSearch(ApplicationResource.Workspaces, cancellationToken))
            categories.Add(await SearchWorkspaces(term, max, cancellationToken));

        return new ServiceSearchResponse { Categories = categories };
    }

    private async Task<GlobalSearchCategoryDto> SearchWorkItems(string term, int max, CancellationToken cancellationToken)
    {
        var workItemQuery = _workDbContext.WorkItems
            .Where(w => w.Title.Contains(term) || ((string)w.Key).Contains(term));

        var workItemCount = await workItemQuery.CountAsync(cancellationToken);
        var workItems = await workItemQuery
            .OrderByDescending(w => (string)w.Key)
            .Select(w => new GlobalSearchResultItemDto
            {
                Title = w.Title,
                Subtitle = w.Workspace.Name,
                Key = (string)w.Key,
                EntityType = nameof(WorkItem),
                AuxKey = (string)w.Workspace.Key
            })
            .Take(max)
            .ToListAsync(cancellationToken);

        return new GlobalSearchCategoryDto
        {
            Name = "Work Items",
            Slug = "work-items",
            Items = workItems,
            TotalCount = workItemCount
        };
    }

    private async Task<GlobalSearchCategoryDto> SearchWorkspaces(string term, int max, CancellationToken cancellationToken)
    {
        var workspaceQuery = _workDbContext.Workspaces
            .Where(ws => !ws.IsDeleted)
            .Where(ws => ws.Name.Contains(term) || ((string)ws.Key).Contains(term));

        var workspaceCount = await workspaceQuery.CountAsync(cancellationToken);
        var workspaces = await workspaceQuery
            .OrderBy(ws => ws.Name)
            .Select(ws => new GlobalSearchResultItemDto
            {
                Title = ws.Name,
                Subtitle = ws.IsActive ? null : "Inactive",
                Key = (string)ws.Key,
                EntityType = nameof(Workspace)
            })
            .Take(max)
            .ToListAsync(cancellationToken);

        return new GlobalSearchCategoryDto
        {
            Name = "Workspaces",
            Slug = "workspaces",
            Items = workspaces,
            TotalCount = workspaceCount
        };
    }
}
