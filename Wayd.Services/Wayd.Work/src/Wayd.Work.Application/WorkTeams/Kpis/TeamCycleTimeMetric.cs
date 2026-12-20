using Wayd.Common.Application.Kpis.Metrics;
using Wayd.Common.Domain.Enums.Organization;
using Wayd.Common.Domain.Enums.Work;
using Wayd.Common.Domain.Kpis;
using Wayd.Work.Application.Persistence;
using Wayd.Work.Application.WorkItems.Queries;
using Wayd.Work.Domain;
using Wayd.Work.Domain.Models.Flow;

namespace Wayd.Work.Application.WorkTeams.Kpis;

/// <summary>
/// Computes <see cref="WorkKpiMetrics.TeamCycleTime"/>: the days from activated to done of a team's Requirement-tier
/// items whose done date falls in the window, its days counted in the team's time zone, reduced to one value by the
/// KPI's sampling — the average or median of the items kept once outliers are trimmed, as the cycle time report does.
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
    public async Task<KpiMetricResult> Measure(Guid subjectId, KpiPeriod period, KpiSampling? sampling, CancellationToken cancellationToken)
    {
        sampling ??= Descriptor.DefaultSampling!;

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

        var items = await CycleTimeWorkItems.Completed(_workDbContext.WorkItems.Where(w => w.TeamId == subjectId), start, end)
            .Select(w => new { Activated = w.ActivatedTimestamp, Done = w.DoneTimestamp })
            .ToListAsync(cancellationToken);

        var days = items.Select(i => CycleTimes.Days(i.Activated, i.Done)).OfType<double>();

        if (CycleTimes.Sample(days, sampling) is { } sample)
            return KpiMetricResult.Of(sample.Value, sample.SampleSize);

        return KpiMetricResult.NoValue(items.Count == 0
            ? $"No items were finished from {period.Start:yyyy-MM-dd} to {period.End:yyyy-MM-dd}."
            : items.Count == 1
                ? $"The one item finished from {period.Start:yyyy-MM-dd} to {period.End:yyyy-MM-dd} never went through Active, so it has no cycle time."
                : $"None of the {items.Count} items finished from {period.Start:yyyy-MM-dd} to {period.End:yyyy-MM-dd} went through Active, so none has a cycle time.");
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The latest write to the team's Requirement-tier items done in each period, whether or not they count toward
    /// the value, so an item activated late or removed after it was done still marks it. Three changes go unseen,
    /// because the item no longer matches or is not stamped: an item moved to another team or out of the period, an
    /// item reopened (its done date is cleared until it is done again), and a status rename that rewrites items in
    /// bulk.
    /// <para>
    /// One pass for any number of periods: the items are read once in done order, and each period's latest write is a
    /// range maximum over the items done inside it.
    /// </para>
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
            .OrderBy(w => w.DoneTimestamp)
            .Select(w => new { Done = w.DoneTimestamp!.Value, Changed = EF.Property<Instant>(w, "SystemLastModified") })
            .ToListAsync(cancellationToken);

        var done = items.Select(i => i.Done).ToArray();
        var latest = new RangeMaximum(items.Select(i => i.Changed).ToArray());

        return bounds
            .Select(b => latest.Over(FirstAtOrAfter(done, b.Start), FirstAtOrAfter(done, b.End)))
            .ToList();
    }

    /// <summary>The index of the first of the ascending <paramref name="sorted"/> at or after <paramref name="value"/>.</summary>
    private static int FirstAtOrAfter(Instant[] sorted, Instant value)
    {
        int low = 0, high = sorted.Length;
        while (low < high)
        {
            var middle = (low + high) / 2;
            if (sorted[middle] < value)
                low = middle + 1;
            else
                high = middle;
        }

        return low;
    }

    /// <summary>
    /// The latest of any run of instants in constant time, after building a sparse table once.
    /// </summary>
    private sealed class RangeMaximum
    {
        private readonly Instant[][] _levels;

        /// <summary>Builds the table over <paramref name="values"/>, kept in their order.</summary>
        public RangeMaximum(Instant[] values)
        {
            var levels = new List<Instant[]> { values };
            for (var width = 2; width <= values.Length; width *= 2)
            {
                var previous = levels[^1];
                var half = width / 2;
                var level = new Instant[values.Length - width + 1];
                for (var i = 0; i < level.Length; i++)
                    level[i] = Instant.Max(previous[i], previous[i + half]);
                levels.Add(level);
            }

            _levels = [.. levels];
        }

        /// <summary>The latest of the values from <paramref name="start"/> up to but not including <paramref name="end"/>; null when the run is empty.</summary>
        public Instant? Over(int start, int end)
        {
            if (end <= start)
                return null;

            var level = 0;
            while ((2 << level) <= end - start)
                level++;

            var row = _levels[level];
            return Instant.Max(row[start], row[end - (1 << level)]);
        }
    }
}