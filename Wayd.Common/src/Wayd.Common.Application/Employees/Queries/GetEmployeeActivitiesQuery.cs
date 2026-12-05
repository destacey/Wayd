using System.Linq.Expressions;
using Wayd.Common.Application.Activities;
using Wayd.Common.Application.Activities.Dtos;
using Wayd.Common.Application.Models;
using Wayd.Common.Application.Persistence;
using Wayd.Common.Domain.Employees;

namespace Wayd.Common.Application.Employees.Queries;

/// <summary>
/// Retrieves activity history for an employee, newest first. Null when no employee has the id or key.
/// </summary>
public sealed record GetEmployeeActivitiesQuery : IQuery<Result<PagedResponse<ActivityLogDto>?>>, IPagedQuery
{
    public GetEmployeeActivitiesQuery(IdOrKey idOrKey, PageRequest paging)
    {
        IdOrKeyFilter = idOrKey.CreateFilter<Employee>();
        Paging = paging;
    }

    /// <summary>Selects the employee by its id or its key.</summary>
    public Expression<Func<Employee, bool>> IdOrKeyFilter { get; }

    /// <summary>The page of entries to return.</summary>
    public PageRequest Paging { get; }
}

/// <summary>Bounds the page a caller may ask for.</summary>
public sealed class GetEmployeeActivitiesQueryValidator : PagedQueryValidator<GetEmployeeActivitiesQuery>;

/// <summary>Resolves the employee and reads the entries recorded against it.</summary>
public sealed class GetEmployeeActivitiesQueryHandler(
    IWaydDbContext waydDbContext,
    IActivityLogReader activityLogReader)
    : IQueryHandler<GetEmployeeActivitiesQuery, Result<PagedResponse<ActivityLogDto>?>>
{
    private readonly IWaydDbContext _waydDbContext = waydDbContext;
    private readonly IActivityLogReader _activityLogReader = activityLogReader;

    /// <summary>Returns the requested page of the employee's activity, or null when the employee does not exist.</summary>
    public async Task<Result<PagedResponse<ActivityLogDto>?>> Handle(
        GetEmployeeActivitiesQuery request, CancellationToken cancellationToken)
    {
        var employeeId = await _waydDbContext.Employees
            .Where(request.IdOrKeyFilter)
            .Select(e => (Guid?)e.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (employeeId is null)
        {
            return Result.Success<PagedResponse<ActivityLogDto>?>(null);
        }

        var activities = await _activityLogReader.Read(
            employeeId.Value,
            aggregateType: nameof(Employee),
            paging: request.Paging,
            cancellationToken: cancellationToken);

        return Result.Success<PagedResponse<ActivityLogDto>?>(activities);
    }
}
