using Wayd.Common.Application.Kpis.Metrics;
using Wayd.Common.Domain.Enums.Organization;
using Wayd.Common.Domain.Enums.Work;
using Wayd.Common.Domain.Kpis;
using Wayd.Common.Domain.StatusWorkflows.Enums;
using Wayd.Work.Application.Persistence;
using Wayd.Work.Domain;

namespace Wayd.Work.Application.WorkTeams.Kpis;

/// <summary>
/// Computes <see cref="WorkKpiMetrics.TeamCycleTime"/>: the median days from activated to done of a team's
/// Requirement-tier items whose done date falls in the window, its days counted in the team's time zone.
/// </summary>
/// <remarks>
/// The same measure for Scrum and Kanban teams: it reads only each item's activated and done dates, never sprints or
/// work item history. Work is attributed to the team an item is on now. An item done without being activated, or
/// done no later than activated, has no cycle time and is left out of the sample.
/// </remarks>
public sealed class TeamCycleTimeMetric(
    IWorkDbContext workDbContext,
    IDispatcher dispatcher,
    ISystemCalendar systemCalendar)
    : IKpiMetric
{
    private readonly IWorkDbContext _workDbContext = workDbContext;
    private readonly IDispatcher _dispatcher = dispatcher;
    private readonly ISystemCalendar _systemCalendar = systemCalendar;

    /// <inheritdoc/>
    public KpiMetricDescriptor Descriptor => WorkKpiMetrics.TeamCycleTime;

    /// <inheritdoc/>
    public async Task<KpiMetricResult> Measure(Guid subjectId, KpiPeriod period, CancellationToken cancellationToken)
    {
        var type = await _workDbContext.WorkTeams
            .Where(t => t.Id == subjectId)
            .Select(t => (TeamType?)t.Type)
            .FirstOrDefaultAsync(cancellationToken);

        if (type is null)
            return KpiMetricResult.NoValue("The team does not exist.");

        if (type != TeamType.Team)
            return KpiMetricResult.NoValue("A team of teams has no cycle time of its own.");

        var calendar = await TeamReportCalendar.Load(_dispatcher, _systemCalendar, subjectId, cancellationToken);
        var start = calendar.StartOf(period.Start);
        var end = calendar.StartOf(period.End.PlusDays(1));

        // Removed items also carry a done timestamp, so the status category is what leaves them out.
        var items = await _workDbContext.WorkItems
            .Where(w => w.TeamId == subjectId)
            .Where(w => w.Type.Level!.Tier == WorkTypeTier.Requirement)
            .Where(w => w.StatusCategory == StatusCategory.Done)
            .Where(w => w.DoneTimestamp >= start && w.DoneTimestamp < end)
            .Where(w => w.ActivatedTimestamp != null && w.ActivatedTimestamp < w.DoneTimestamp)
            .Select(w => new { Activated = w.ActivatedTimestamp!.Value, Done = w.DoneTimestamp!.Value })
            .ToListAsync(cancellationToken);

        if (items.Count == 0)
            return KpiMetricResult.NoValue($"No items were finished from {period.Start:yyyy-MM-dd} to {period.End:yyyy-MM-dd}.");

        var days = items.Select(i => (i.Done - i.Activated).TotalDays).Order().ToList();
        var middle = days.Count / 2;
        var median = days.Count % 2 == 1 ? days[middle] : (days[middle - 1] + days[middle]) / 2;

        return KpiMetricResult.Of(median, days.Count);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The latest write to the team's Requirement-tier items done in each period, whether or not they count toward
    /// the value, so an item reopened or activated late still marks it. Two changes go unseen: an item moved to
    /// another team or out of the period, which no longer matches, and a status rename that rewrites items in bulk,
    /// which does not stamp them.
    /// </remarks>
    public async Task<IReadOnlyList<Instant?>> LastChanged(Guid subjectId, IReadOnlyList<KpiPeriod> periods, CancellationToken cancellationToken)
    {
        if (periods.Count == 0)
            return [];

        var calendar = await TeamReportCalendar.Load(_dispatcher, _systemCalendar, subjectId, cancellationToken);
        var bounds = periods
            .Select(p => (Start: calendar.StartOf(p.Start), End: calendar.StartOf(p.End.PlusDays(1))))
            .ToList();
        var from = bounds.Min(b => b.Start);
        var until = bounds.Max(b => b.End);

        // SystemLastModified is the audit shadow column SaveChanges stamps on every row it writes.
        var items = await _workDbContext.WorkItems
            .Where(w => w.TeamId == subjectId)
            .Where(w => w.Type.Level!.Tier == WorkTypeTier.Requirement)
            .Where(w => w.DoneTimestamp >= from && w.DoneTimestamp < until)
            .Select(w => new { Done = w.DoneTimestamp!.Value, Changed = EF.Property<Instant>(w, "SystemLastModified") })
            .ToListAsync(cancellationToken);

        return bounds
            .Select(b => items.Where(i => i.Done >= b.Start && i.Done < b.End).Select(i => (Instant?)i.Changed).Max())
            .ToList();
    }
}
