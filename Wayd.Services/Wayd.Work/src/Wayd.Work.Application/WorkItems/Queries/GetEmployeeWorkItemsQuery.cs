using Wayd.Common.Domain.StatusWorkflows.Enums;
using Wayd.Work.Application.Persistence;
using Wayd.Work.Application.WorkItems.Dtos;

namespace Wayd.Work.Application.WorkItems.Queries;

public sealed record GetEmployeeWorkItemsQuery(
    Guid EmployeeId,
    StatusCategory[]? StatusCategories = null,
    Instant? DoneFrom = null,
    Instant? DoneTo = null)
    : IQuery<List<WorkItemListDto>>;

public sealed class GetEmployeeWorkItemsQueryHandler(
    IWorkDbContext workDbContext)
    : IQueryHandler<GetEmployeeWorkItemsQuery, List<WorkItemListDto>>
{
    private readonly IWorkDbContext _workDbContext = workDbContext;

    public async Task<List<WorkItemListDto>> Handle(GetEmployeeWorkItemsQuery request, CancellationToken cancellationToken)
    {
        return await EmployeeWorkItems
            .Matching(_workDbContext.WorkItems, request.EmployeeId, request.StatusCategories, request.DoneFrom, request.DoneTo)
            .OrderBy(item => item.StackRank)
            .ThenBy(item => item.Id)
            .ProjectWorkItemsTo<WorkItemListDto>()
            .ToListAsync(cancellationToken);
    }
}
