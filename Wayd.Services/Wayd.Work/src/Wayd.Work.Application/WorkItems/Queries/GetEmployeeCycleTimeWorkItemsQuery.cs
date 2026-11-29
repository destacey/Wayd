using Wayd.Work.Application.Persistence;
using Wayd.Work.Application.WorkItems.Dtos;

namespace Wayd.Work.Application.WorkItems.Queries;

/// <summary>
/// The Requirement-tier work items assigned to an employee that were done from <paramref name="From"/> to
/// <paramref name="To"/>, both inclusive and counted in the system time zone, since an employee has none of
/// their own. With neither given, the range is the 90 days before today in that zone, through today.
/// </summary>
public sealed record GetEmployeeCycleTimeWorkItemsQuery(
    Guid EmployeeId,
    LocalDate? From = null,
    LocalDate? To = null) : IQuery<Result<CycleTimeWorkItemsDto>>;

public sealed class GetEmployeeCycleTimeWorkItemsQueryValidator : AbstractValidator<GetEmployeeCycleTimeWorkItemsQuery>
{
    public GetEmployeeCycleTimeWorkItemsQueryValidator()
    {
        CycleTimeRangeRules.Apply(this, q => q.From, q => q.To);
    }
}

public sealed class GetEmployeeCycleTimeWorkItemsQueryHandler(
    IWorkDbContext workDbContext,
    ISystemCalendar systemCalendar)
    : IQueryHandler<GetEmployeeCycleTimeWorkItemsQuery, Result<CycleTimeWorkItemsDto>>
{
    private readonly IWorkDbContext _workDbContext = workDbContext;
    private readonly ISystemCalendar _systemCalendar = systemCalendar;

    public async Task<Result<CycleTimeWorkItemsDto>> Handle(GetEmployeeCycleTimeWorkItemsQuery request, CancellationToken cancellationToken)
    {
        var range = CycleTimeWorkItems.ResolveRange(request.From, request.To, await _systemCalendar.Today(cancellationToken));
        if (range.IsFailure)
            return Result.Failure<CycleTimeWorkItemsDto>(range.Error);

        var (from, to) = range.Value;
        var zone = await _systemCalendar.Zone(cancellationToken);
        var workItems = await CycleTimeWorkItems.Load(
            _workDbContext.WorkItems.Where(w => w.AssignedToId == request.EmployeeId),
            from.AtStartOfDayInZone(zone).ToInstant(),
            to.PlusDays(1).AtStartOfDayInZone(zone).ToInstant(),
            cancellationToken);

        return new CycleTimeWorkItemsDto
        {
            From = from,
            To = to,
            TimeZone = zone.Id,
            WorkItems = workItems,
        };
    }
}
