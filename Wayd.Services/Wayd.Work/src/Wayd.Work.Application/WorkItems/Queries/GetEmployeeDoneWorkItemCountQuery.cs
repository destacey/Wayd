using Wayd.Common.Domain.StatusWorkflows.Enums;
using Wayd.Work.Application.Persistence;
using Wayd.Work.Application.WorkItems.Dtos;

namespace Wayd.Work.Application.WorkItems.Queries;

/// <summary>
/// Counts the work items assigned to an employee that were done from <paramref name="DoneFrom"/> to
/// <paramref name="DoneTo"/>, both inclusive and either open when null: the length of
/// <see cref="GetEmployeeWorkItemsQuery"/>'s list for the Done status category.
/// </summary>
public sealed record GetEmployeeDoneWorkItemCountQuery(
    Guid EmployeeId,
    Instant? DoneFrom = null,
    Instant? DoneTo = null) : IQuery<WorkItemCountDto>;

public sealed class GetEmployeeDoneWorkItemCountQueryHandler(IWorkDbContext workDbContext) : IQueryHandler<GetEmployeeDoneWorkItemCountQuery, WorkItemCountDto>
{
    private readonly IWorkDbContext _workDbContext = workDbContext;

    public async Task<WorkItemCountDto> Handle(GetEmployeeDoneWorkItemCountQuery request, CancellationToken cancellationToken) =>
        new(await EmployeeWorkItems
            .Matching(_workDbContext.WorkItems, request.EmployeeId, [StatusCategory.Done], request.DoneFrom, request.DoneTo)
            .CountAsync(cancellationToken));
}
