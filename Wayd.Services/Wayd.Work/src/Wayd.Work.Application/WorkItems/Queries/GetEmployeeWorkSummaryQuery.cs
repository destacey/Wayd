using Wayd.Work.Application.Persistence;
using Wayd.Work.Application.WorkItems.Dtos;
using Wayd.Work.Domain.Models.Flow;

namespace Wayd.Work.Application.WorkItems.Queries;

/// <summary>
/// Gets an employee's open work item count and recent cycle time without loading the work items. The cycle time
/// covers the range <see cref="GetEmployeeCycleTimeWorkItemsQuery"/> uses when given no dates, so it agrees with
/// the report.
/// </summary>
public sealed record GetEmployeeWorkSummaryQuery(Guid EmployeeId) : IQuery<EmployeeWorkSummaryDto>;

public sealed class GetEmployeeWorkSummaryQueryHandler(
    IWorkDbContext workDbContext,
    ISystemCalendar systemCalendar)
    : IQueryHandler<GetEmployeeWorkSummaryQuery, EmployeeWorkSummaryDto>
{
    private readonly IWorkDbContext _workDbContext = workDbContext;
    private readonly ISystemCalendar _systemCalendar = systemCalendar;

    public async Task<EmployeeWorkSummaryDto> Handle(GetEmployeeWorkSummaryQuery request, CancellationToken cancellationToken)
    {
        var openCount = await EmployeeWorkItems
            .Matching(_workDbContext.WorkItems, request.EmployeeId, OpenWorkItems.Categories, null, null)
            .CountAsync(cancellationToken);

        var (from, to) = CycleTimeWorkItems.DefaultRange(await _systemCalendar.Today(cancellationToken));
        var zone = await _systemCalendar.Zone(cancellationToken);
        // The report's list reads the workspace, whose query filter drops items in a deleted one; this does not.
        var completed = await CycleTimeWorkItems
            .Completed(
                _workDbContext.WorkItems.Where(w => w.AssignedToId == request.EmployeeId && !w.Workspace.IsDeleted),
                from.AtStartOfDayInZone(zone).ToInstant(),
                to.PlusDays(1).AtStartOfDayInZone(zone).ToInstant())
            .Select(w => new { w.ActivatedTimestamp, w.DoneTimestamp })
            .ToListAsync(cancellationToken);

        return new EmployeeWorkSummaryDto
        {
            OpenWorkItemsCount = openCount,
            CycleTime = CycleTimeSummary.Of(
                [.. completed.Select(w => CycleTimes.Days(w.ActivatedTimestamp, w.DoneTimestamp)).OfType<double>()]),
        };
    }
}
