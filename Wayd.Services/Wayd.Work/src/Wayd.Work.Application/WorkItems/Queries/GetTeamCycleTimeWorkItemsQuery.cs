using System.Linq.Expressions;
using Wayd.Common.Application.Models.Organizations;
using Wayd.Work.Application.Persistence;
using Wayd.Work.Application.WorkItems.Dtos;
using Wayd.Work.Application.WorkTeams;

namespace Wayd.Work.Application.WorkItems.Queries;

/// <summary>
/// The Requirement-tier work items a team owns that were done from <paramref name="From"/> to
/// <paramref name="To"/>, both inclusive and counted in the time zone of the team's operating model. With
/// neither given, the range is the 90 days before today in that zone, through today.
/// </summary>
public sealed record GetTeamCycleTimeWorkItemsQuery(
    TeamIdOrCode TeamIdOrCode,
    LocalDate? From = null,
    LocalDate? To = null) : IQuery<Result<CycleTimeWorkItemsDto?>>;

public sealed class GetTeamCycleTimeWorkItemsQueryValidator : AbstractValidator<GetTeamCycleTimeWorkItemsQuery>
{
    public GetTeamCycleTimeWorkItemsQueryValidator()
    {
        CycleTimeRangeRules.Apply(this, q => q.From, q => q.To);
    }
}

public sealed class GetTeamCycleTimeWorkItemsQueryHandler(
    IWorkDbContext workDbContext,
    IDispatcher dispatcher,
    IDateTimeProvider dateTimeProvider,
    ISystemCalendar systemCalendar)
    : IQueryHandler<GetTeamCycleTimeWorkItemsQuery, Result<CycleTimeWorkItemsDto?>>
{
    private readonly IWorkDbContext _workDbContext = workDbContext;
    private readonly IDispatcher _dispatcher = dispatcher;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;
    private readonly ISystemCalendar _systemCalendar = systemCalendar;

    public async Task<Result<CycleTimeWorkItemsDto?>> Handle(GetTeamCycleTimeWorkItemsQuery request, CancellationToken cancellationToken)
    {
        var teamId = await _workDbContext.WorkTeams
            .Where(request.TeamIdOrCode.Match<Expression<Func<WorkTeam, bool>>>(
                id => t => t.Id == id,
                code => t => t.Code == code))
            .Select(t => (Guid?)t.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (teamId is null)
            return Result.Success<CycleTimeWorkItemsDto?>(null);

        var calendar = await TeamReportCalendar.Load(_dispatcher, _systemCalendar, teamId.Value, cancellationToken);
        var range = CycleTimeWorkItems.ResolveRange(request.From, request.To, calendar.DateOf(_dateTimeProvider.Now));
        if (range.IsFailure)
            return Result.Failure<CycleTimeWorkItemsDto?>(range.Error);

        var (from, to) = range.Value;
        var workItems = await CycleTimeWorkItems.Load(
            _workDbContext.WorkItems.Where(w => w.TeamId == teamId.Value),
            calendar.StartOf(from),
            calendar.StartOf(to.PlusDays(1)),
            cancellationToken);

        return new CycleTimeWorkItemsDto
        {
            From = from,
            To = to,
            TimeZone = calendar.ZoneOn(to).Id,
            WorkItems = workItems,
        };
    }
}
