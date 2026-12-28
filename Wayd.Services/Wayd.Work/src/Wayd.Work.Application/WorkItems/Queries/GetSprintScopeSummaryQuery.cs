using System.Linq.Expressions;
using Wayd.Common.Application.Models;
using Wayd.Common.Application.SystemSettings;
using Wayd.Common.Domain.Settings;
using Wayd.Work.Application.Iterations.Sprints;
using Wayd.Work.Application.Persistence;
using Wayd.Work.Application.WorkItems.Dtos;
using Wayd.Work.Domain.Models.SprintScope;

namespace Wayd.Work.Application.WorkItems.Queries;

/// <summary>
/// Gets the totals of a sprint's scope without loading its work items, for a reader that shows only figures;
/// <see cref="GetSprintScopeQuery"/> lists the items behind them. Null when there is no such sprint, or it has no
/// planned dates to measure between.
/// </summary>
public sealed record GetSprintScopeSummaryQuery : IQuery<SprintScopeSummaryDto?>
{
    public GetSprintScopeSummaryQuery(IdOrKey idOrKey)
    {
        IdOrKeyFilter = idOrKey.CreateFilter<Iteration>();
    }

    public Expression<Func<Iteration, bool>> IdOrKeyFilter { get; }
}

public sealed class GetSprintScopeSummaryQueryHandler(
    IWorkDbContext workDbContext,
    IDispatcher dispatcher,
    ISettings<SchedulingSettings> schedulingSettings,
    ISettings<GeneralSettings> generalSettings,
    IDateTimeProvider dateTimeProvider)
    : IQueryHandler<GetSprintScopeSummaryQuery, SprintScopeSummaryDto?>
{
    private readonly IWorkDbContext _workDbContext = workDbContext;
    private readonly IDispatcher _dispatcher = dispatcher;
    private readonly ISettings<SchedulingSettings> _schedulingSettings = schedulingSettings;
    private readonly ISettings<GeneralSettings> _generalSettings = generalSettings;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;

    public async Task<SprintScopeSummaryDto?> Handle(GetSprintScopeSummaryQuery request, CancellationToken cancellationToken)
    {
        var history = await _workDbContext.LoadSprintScopeHistory(_dispatcher, _schedulingSettings, _generalSettings, request.IdOrKeyFilter, cancellationToken);
        if (history is null)
            return null;

        var window = history.Window;
        var report = SprintScopeReport.Build(window, history.SizingMethod, history.Periods, _dateTimeProvider.Now);

        return new SprintScopeSummaryDto
        {
            SprintId = history.Sprint.Id,
            SizingMethod = history.SizingMethod,
            EffectiveStart = window.Start,
            StartIsActual = window.StartIsActual,
            EffectiveEnd = window.End,
            EndIsActual = window.EndIsActual,
            LastDay = window.LastDay,
            TimeZone = window.TimeZone.Id,
            HasTeam = history.Sprint.TeamId is not null,
            HistoryIncomplete = history.HistoryIncomplete,
            // A deleted work item takes its history with it, so every item counted here is one the full report lists.
            Totals = SprintScopeTotalsDto.From(report.Totals),
            Ideal = [.. SprintIdealLine.Build(window, history.WorkingDays).Select(SprintIdealPointDto.From)],
        };
    }
}
