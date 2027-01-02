using Wayd.Common.Application.Models;
using Wayd.Common.Domain.Enums.Work;
using Wayd.Work.Application.Persistence;
using Wayd.Work.Application.WorkItems.Dtos;

namespace Wayd.Work.Application.WorkItems.Queries;

/// <summary>Finds work items across every workspace by key, parent key or title.</summary>
/// <param name="SearchTerm">The text to match.</param>
/// <param name="Top">The most work items to return.</param>
/// <param name="Tier">When set, only work items whose type is in this tier.</param>
public sealed record SearchWorkItemsQuery(string SearchTerm, int Top, WorkTypeTier? Tier = null) : IQuery<Result<IReadOnlyCollection<WorkItemListDto>>>;

/// <summary>
/// Refuses a blank term, which would match every work item, a term over 256 characters, and a
/// <see cref="SearchWorkItemsQuery.Top"/> outside the page sizes.
/// </summary>
public sealed class SearchWorkItemsQueryValidator : CustomValidator<SearchWorkItemsQuery>
{
    public SearchWorkItemsQueryValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(q => q.SearchTerm)
            .NotEmpty()
            .MaximumLength(256);

        RuleFor(q => q.Top)
            .InclusiveBetween(1, PageSizes.Max);

        RuleFor(q => q.Tier)
            .IsInEnum();
    }
}

/// <summary>Returns the matching work items in key order, at most <see cref="SearchWorkItemsQuery.Top"/> of them.</summary>
public sealed class SearchWorkItemsQueryHandler(IWorkDbContext workDbContext) : IQueryHandler<SearchWorkItemsQuery, Result<IReadOnlyCollection<WorkItemListDto>>>
{
    private readonly IWorkDbContext _workDbContext = workDbContext;

    public async Task<Result<IReadOnlyCollection<WorkItemListDto>>> Handle(SearchWorkItemsQuery request, CancellationToken cancellationToken)
    {
        return await _workDbContext.SearchWorkItems(request.SearchTerm, request.Tier, request.Top)
            .ProjectWorkItemsTo<WorkItemListDto>()
            .ToArrayAsync(cancellationToken);
    }
}
