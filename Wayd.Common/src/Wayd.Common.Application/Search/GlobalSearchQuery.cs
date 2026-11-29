using Wayd.Common.Application.Search.Dtos;

namespace Wayd.Common.Application.Search;

/// <summary>Searches every module for records whose name or key contains <paramref name="SearchTerm"/>.</summary>
/// <param name="SearchTerm">The text to match.</param>
/// <param name="MaxResultsPerCategory">The most records to return in each category.</param>
public sealed record GlobalSearchQuery(string SearchTerm, int MaxResultsPerCategory = 5)
    : IQuery<Result<GlobalSearchResultDto>>;

/// <summary>
/// Asks each module for its categories and keeps those with a match. Each module returns only the categories the
/// caller may view (<see cref="SearchCategoryAccess.CanSearch"/>), so this handler does no permission check of its own.
/// </summary>
public sealed class GlobalSearchQueryHandler(IDispatcher dispatcher, ILogger<GlobalSearchQueryHandler> logger)
    : IQueryHandler<GlobalSearchQuery, Result<GlobalSearchResultDto>>
{
    private const string AppRequestName = nameof(GlobalSearchQuery);

    private readonly IDispatcher _dispatcher = dispatcher;
    private readonly ILogger<GlobalSearchQueryHandler> _logger = logger;

    /// <summary>Returns the matching categories of every module, in module order.</summary>
    public async Task<Result<GlobalSearchResultDto>> Handle(GlobalSearchQuery request, CancellationToken cancellationToken)
    {
        var searchRequest = new ServiceSearchRequest(request.SearchTerm, request.MaxResultsPerCategory);
        var allCategories = new List<GlobalSearchCategoryDto>();

        // Sequentially: the modules share one DbContext, which is not thread-safe.
        allCategories.AddRange(await DispatchServiceSearch(new SearchWorkForGlobalSearchQuery(searchRequest), cancellationToken));
        allCategories.AddRange(await DispatchServiceSearch(new SearchOrganizationForGlobalSearchQuery(searchRequest), cancellationToken));
        allCategories.AddRange(await DispatchServiceSearch(new SearchPlanningForGlobalSearchQuery(searchRequest), cancellationToken));
        allCategories.AddRange(await DispatchServiceSearch(new SearchPpmForGlobalSearchQuery(searchRequest), cancellationToken));

        var result = new GlobalSearchResultDto
        {
            Categories = allCategories.Where(c => c.Items.Count > 0).ToList()
        };

        return Result.Success(result);
    }

    private async Task<IReadOnlyList<GlobalSearchCategoryDto>> DispatchServiceSearch<TQuery>(
        TQuery query, CancellationToken cancellationToken)
        where TQuery : IQuery<ServiceSearchResponse>
    {
        try
        {
            var response = await _dispatcher.Send(query, cancellationToken);
            return response.Categories;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "{AppRequestName}: Service search {ServiceQuery} failed.", AppRequestName, typeof(TQuery).Name);
            return [];
        }
    }
}

/// <summary>Global search's request to the Work module.</summary>
public sealed record SearchWorkForGlobalSearchQuery(ServiceSearchRequest Request)
    : IQuery<ServiceSearchResponse>, ILongRunningRequest;

/// <summary>Global search's request to the Organization module.</summary>
public sealed record SearchOrganizationForGlobalSearchQuery(ServiceSearchRequest Request)
    : IQuery<ServiceSearchResponse>, ILongRunningRequest;

/// <summary>Global search's request to the Planning module.</summary>
public sealed record SearchPlanningForGlobalSearchQuery(ServiceSearchRequest Request)
    : IQuery<ServiceSearchResponse>, ILongRunningRequest;

/// <summary>Global search's request to the Project Portfolio Management module.</summary>
public sealed record SearchPpmForGlobalSearchQuery(ServiceSearchRequest Request)
    : IQuery<ServiceSearchResponse>, ILongRunningRequest;
