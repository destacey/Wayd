using System.Linq.Expressions;
using Wayd.Common.Application.Dtos;
using Wayd.Common.Application.Models;
using Wayd.Common.Application.SystemSettings;
using Wayd.Common.Domain.Enums.Planning;
using Wayd.Common.Domain.Settings;
using Wayd.Work.Application.Iterations.Dtos;
using Wayd.Work.Application.Iterations.Sprints;
using Wayd.Work.Domain.Models;
using Wayd.Work.Application.Persistence;

namespace Wayd.Work.Application.Iterations.Queries;

public sealed record GetSprintQuery : IQuery<SprintDetailsDto?>
{
    public GetSprintQuery(IdOrKey idOrKey)
    {
        IdOrKeyFilter = idOrKey.CreateFilter<Iteration>();
    }

    public Expression<Func<Iteration, bool>> IdOrKeyFilter { get; }
}

public sealed class GetSprintQueryHandler(
    IWorkDbContext workDbContext,
    IDispatcher dispatcher,
    ISettings<SchedulingSettings> schedulingSettings,
    ISettings<GeneralSettings> generalSettings,
    ICurrentPrincipal currentPrincipal,
    IDateTimeProvider dateTimeProvider,
    ISystemCalendar systemCalendar)
    : IQueryHandler<GetSprintQuery, SprintDetailsDto?>
{
    private readonly IWorkDbContext _workDbContext = workDbContext;
    private readonly IDispatcher _dispatcher = dispatcher;
    private readonly ISettings<SchedulingSettings> _schedulingSettings = schedulingSettings;
    private readonly ISettings<GeneralSettings> _generalSettings = generalSettings;
    private readonly ICurrentPrincipal _currentPrincipal = currentPrincipal;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;
    private readonly ISystemCalendar _systemCalendar = systemCalendar;

    public async Task<SprintDetailsDto?> Handle(GetSprintQuery request, CancellationToken cancellationToken)
    {
        var sprint = await _workDbContext.Iterations
            .Where(request.IdOrKeyFilter)
            .Where(i => i.Type == IterationType.Sprint)
            .Include(i => i.Team)
            .Include(i => i.SourceSystem)
            .AsNoTracking()
            .FirstOrDefaultAsync(cancellationToken);

        if (sprint is null)
            return null;

        var details = sprint.Adapt<SprintDetailsDto>();
        details.WorkingDayHours = (await _schedulingSettings.Get(cancellationToken)).WorkingDayHours;
        var now = _dateTimeProvider.Now;

        var sprintTypes = await _dispatcher.ResolveSprintTypes([sprint], cancellationToken);
        (details.SprintType, details.SprintTypeSource) = sprintTypes[sprint.Id];

        if (sprint.TeamId is not { } teamId)
        {
            var states = await _dispatcher.BuildIterationStateReader(_schedulingSettings, _generalSettings, [], now, cancellationToken);
            details.State = SimpleNavigationDto.FromEnum(states.StateOf(sprint));
            return details;
        }

        var timeline = await _workDbContext.LoadTeamSprintTimeline(_dispatcher, _schedulingSettings, _generalSettings, teamId, tracked: false, cancellationToken);
        await details.Resolve(sprint, timeline, _currentPrincipal, _dispatcher, now, await _systemCalendar.DayOf(now, cancellationToken), cancellationToken);

        return details;
    }
}
