using Wayd.Common.Application.Kpis.Metrics;
using Wayd.Common.Application.Metrics;
using Wayd.Common.Application.Requests.Organization;
using Wayd.Common.Domain.Enums.Organization;
using Wayd.Common.Domain.Kpis;
using Wayd.Common.Domain.Metrics;
using Wayd.Work.Application.Iterations.Dtos;
using Wayd.Work.Application.Iterations.Queries;
using Wayd.Work.Application.Persistence;
using Wayd.Work.Application.WorkItems.Queries;
using Wayd.Work.Application.WorkTeams.Dtos;
using Wayd.Work.Application.WorkTeams.Kpis;
using Wayd.Work.Application.WorkTeams.Queries;
using Wayd.Work.Domain;
using Wayd.Work.Domain.Models;

namespace Wayd.Work.Application.WorkTeams.Metrics;

/// <summary>
/// Computes the <see cref="WorkMetrics"/> for a team's page, through the calculations its reports use: the sprint
/// metrics report for velocity, predictability and say/do, the cadence metrics report for a Kanban team's velocity,
/// and the cycle time KPI's measure for cycle time.
/// </summary>
/// <remarks>
/// Amounts count in the team's sizing method now, as its reports do; a report that cannot compare sprints sized
/// differently leaves them out. Work is attributed to the team an item is on now. Each report runs once per window
/// asked for, so a team's three sprint metrics over one window read its sprints once.
/// </remarks>
public sealed class TeamMetricCalculator(
    IWorkDbContext workDbContext,
    IDispatcher dispatcher,
    ISystemCalendar systemCalendar,
    IDateTimeProvider dateTimeProvider)
    : IMetricCalculator
{
    private readonly IWorkDbContext _workDbContext = workDbContext;
    private readonly IDispatcher _dispatcher = dispatcher;
    private readonly ISystemCalendar _systemCalendar = systemCalendar;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;

    private static readonly HashSet<string> Codes = new(WorkMetrics.All.Select(m => m.Code), StringComparer.OrdinalIgnoreCase);

    /// <inheritdoc/>
    public string SubjectType => WorkMetrics.TeamSubjectType;

    /// <inheritdoc/>
    public bool Computes(MetricDescriptor metric) => metric is not null && Codes.Contains(metric.Code);

    /// <inheritdoc/>
    public async Task<IReadOnlyList<MetricValue>> Compute(Guid subjectId, IReadOnlyList<MetricComputation> metrics, CancellationToken cancellationToken)
    {
        var run = new Run(this, subjectId, _dateTimeProvider.Now);
        var schedule = await _dispatcher.Send(new GetTeamScheduleHistoryQuery(subjectId), cancellationToken);
        run.Current = schedule.InEffectAt(run.Now);
        run.SizingMethod = (run.Current ?? schedule.LastOrDefault())?.SizingMethod ?? SizingMethod.Count;
        run.HasEverBeenScrum = schedule.Any(p => p.Methodology == Methodology.Scrum);

        var values = new List<MetricValue>(metrics.Count);
        foreach (var metric in metrics)
            values.Add(await run.Compute(metric, cancellationToken));

        return values;
    }

    /// <summary>One team's computation: the reports it has read so far, by window, so none runs twice.</summary>
    private sealed class Run(TeamMetricCalculator owner, Guid teamId, Instant now)
    {
        private readonly Dictionary<int, TeamSprintMetricsDto?> _sprintMetrics = [];
        private readonly Dictionary<int, TeamCadenceMetricsDto?> _cadenceMetrics = [];
        private TeamReportCalendar? _calendar;

        public Instant Now { get; } = now;

        /// <summary>The team's operating model now; null when it has none in effect.</summary>
        public TeamSchedulePeriodDto? Current { get; set; }

        /// <summary>The sizing method amounts are counted in: the one in effect now, or the latest the team had.</summary>
        public SizingMethod SizingMethod { get; set; }

        /// <summary>Whether any of the team's operating models, past, present or planned, is Scrum.</summary>
        public bool HasEverBeenScrum { get; set; }

        /// <summary>
        /// Whether velocity is read over cadence periods: for a Kanban team with a cadence now, and for a team that
        /// never ran Scrum, whose velocity can only come from a cadence it had. Kept in step with the team overview,
        /// which labels the card's window by the same rule.
        /// </summary>
        private bool VelocityByCadence =>
            Current is { Methodology: Methodology.Kanban, Cadence: not null } || !HasEverBeenScrum;

        public async Task<MetricValue> Compute(MetricComputation computation, CancellationToken cancellationToken)
        {
            var metric = computation.Metric;
            var code = metric.Code;
            int Length() => computation.Window?.Length ?? throw new ArgumentException($"{metric.Name} is computed over a window, and none was given.", nameof(computation));

            if (string.Equals(code, WorkMetrics.TeamVelocity.Code, StringComparison.OrdinalIgnoreCase))
                return VelocityByCadence
                    ? await CadenceVelocity(code, Length(), cancellationToken)
                    : await SprintMetric(code, Length(), s => s.Velocity, cancellationToken);
            if (string.Equals(code, WorkMetrics.TeamPredictability.Code, StringComparison.OrdinalIgnoreCase))
                return await SprintMetric(code, Length(), s => s.Predictability, cancellationToken);
            if (string.Equals(code, WorkMetrics.TeamSayDo.Code, StringComparison.OrdinalIgnoreCase))
                return await SprintMetric(code, Length(), s => s.SayDo, cancellationToken);
            if (string.Equals(code, WorkMetrics.TeamCycleTime.Code, StringComparison.OrdinalIgnoreCase))
                return await CycleTime(code, Length(), computation.Sampling, cancellationToken);
            if (string.Equals(code, WorkMetrics.TeamThroughput.Code, StringComparison.OrdinalIgnoreCase))
                return await Throughput(code, Length(), cancellationToken);
            if (string.Equals(code, WorkMetrics.TeamWorkInProgress.Code, StringComparison.OrdinalIgnoreCase))
                return await WorkInProgress(code, cancellationToken);
            if (string.Equals(code, WorkMetrics.TeamOldestItemAge.Code, StringComparison.OrdinalIgnoreCase))
                return await OldestItemAge(code, cancellationToken);

            throw new ArgumentException($"'{code}' is not a Work metric.", nameof(computation));
        }

        /// <summary>A sprint metric's average over the team's recent completed sprints, as the sprint metrics report measures it.</summary>
        private async Task<MetricValue> SprintMetric(
            string code, int sprints, Func<SprintMetricSummariesDto, SprintMetricSummaryDto?> pick, CancellationToken cancellationToken)
        {
            if (!_sprintMetrics.TryGetValue(sprints, out var report))
            {
                report = await owner._dispatcher.Send(new GetTeamSprintMetricsQuery(teamId, sprints), cancellationToken);
                _sprintMetrics[sprints] = report;
            }

            if (report is null)
                return MetricValue.NoValue(code, "The team has no sprints to measure.");

            if (report.Sprints.Count == 0)
                return MetricValue.NoValue(code, $"None of the team's last {sprints} completed sprints could be measured.", report.SizingMethod);

            // The estimate summary is the count summary for a team that sizes by count. Until a sprint is in the
            // team's sizing method there is nothing to average in it, so every sprint metric is counted by item
            // together, never one alone, so a card's metrics share a unit with each other and with the report.
            var inEstimate = report.Sprints.Any(s => s.InEstimateAverages);
            var sizingMethod = inEstimate ? report.SizingMethod : SizingMethod.Count;

            return pick(inEstimate ? report.ByEstimate : report.ByCount) is { } summary
                ? MetricValue.Of(code, summary.Average, sizingMethod, summary.Sprints)
                : MetricValue.NoValue(code, $"None of the {report.Sprints.Count} sprints measured had a commitment {UnitPhrase(sizingMethod)} to compare with.", sizingMethod);
        }

        /// <summary>How a commitment is counted, for a reason: "in story points", "by work item".</summary>
        private static string UnitPhrase(SizingMethod sizingMethod) => sizingMethod switch
        {
            SizingMethod.StoryPoints => "in story points",
            SizingMethod.Effort => "in effort",
            SizingMethod.Size => "in size",
            _ => "by work item",
        };

        /// <summary>A Kanban team's velocity over its recent completed cadence periods, as the cadence metrics report measures it.</summary>
        private async Task<MetricValue> CadenceVelocity(string code, int periods, CancellationToken cancellationToken)
        {
            if (!_cadenceMetrics.TryGetValue(periods, out var report))
            {
                report = await owner._dispatcher.Send(new GetTeamCadenceMetricsQuery(teamId, periods), cancellationToken);
                _cadenceMetrics[periods] = report;
            }

            if (report is null)
                return MetricValue.NoValue(code, "The team has no cadence periods to measure.");

            if (report.ByEstimate is { } estimated)
                return MetricValue.Of(code, estimated.Average, report.SizingMethod, estimated.Periods);
            if (report.ByCount is { } counted)
                return MetricValue.Of(code, counted.Average, SizingMethod.Count, counted.Periods);

            return MetricValue.NoValue(code, $"None of the team's last {periods} cadence periods has ended.", report.SizingMethod);
        }

        /// <summary>The team's cycle time over the last <paramref name="days"/> days, as its cycle time KPI measures it.</summary>
        private async Task<MetricValue> CycleTime(string code, int days, KpiSampling? sampling, CancellationToken cancellationToken)
        {
            var today = (await Calendar(cancellationToken)).DateOf(Now);
            var measure = new TeamCycleTimeMetric(owner._workDbContext, owner._dispatcher, owner._systemCalendar);
            var result = await measure.Measure(teamId, new KpiPeriod(today.PlusDays(1 - days), today), sampling, cancellationToken);

            return result.Value is { } value
                ? MetricValue.Of(code, value.Value, sampleSize: value.SampleSize)
                : MetricValue.NoValue(code, result.NoValueReason ?? $"No items were finished in the last {days} days.");
        }

        /// <summary>The work the team finished in the last <paramref name="days"/> days, by done date, in its sizing method.</summary>
        private async Task<MetricValue> Throughput(string code, int days, CancellationToken cancellationToken)
        {
            var calendar = await Calendar(cancellationToken);
            var today = calendar.DateOf(Now);
            var start = calendar.StartOf(today.PlusDays(1 - days));
            var end = calendar.StartOf(today.PlusDays(1));

            var items = await CycleTimeWorkItems.Completed(owner._workDbContext.WorkItems.Where(w => w.TeamId == teamId), start, end)
                .Select(w => new { w.StoryPoints, w.Effort, w.Size })
                .ToListAsync(cancellationToken);

            return Amount(code, [.. items.Select(i => WorkItemEstimate.Of(SizingMethod, i.StoryPoints, i.Effort, i.Size))]);
        }

        /// <summary>The team's work in progress now, in its sizing method.</summary>
        private async Task<MetricValue> WorkInProgress(string code, CancellationToken cancellationToken)
        {
            var items = await FlowWorkItems.InProgress(owner._workDbContext.WorkItems.Where(w => w.TeamId == teamId))
                .Select(w => new { w.StoryPoints, w.Effort, w.Size })
                .ToListAsync(cancellationToken);

            return Amount(code, [.. items.Select(i => WorkItemEstimate.Of(SizingMethod, i.StoryPoints, i.Effort, i.Size))]);
        }

        /// <summary>
        /// The total of <paramref name="estimates"/>, an unestimated item adding nothing, over the items that carry one:
        /// the sample is what the value is made of, so an unestimated item is not counted in it.
        /// </summary>
        private MetricValue Amount(string code, IReadOnlyList<double?> estimates) =>
            MetricValue.Of(code, estimates.Sum(e => e ?? 0), SizingMethod, estimates.Count(e => e is not null));

        /// <summary>The days since the team's longest-running item in progress was activated.</summary>
        private async Task<MetricValue> OldestItemAge(string code, CancellationToken cancellationToken)
        {
            var oldest = await owner._dispatcher.Send(new GetTeamsOldestInProgressWorkItemQuery([teamId]), cancellationToken);

            if (oldest.TryGetValue(teamId, out var item))
                return MetricValue.Of(code, Math.Max(0, (Now - item.ActivatedOn).TotalDays));

            // The oldest item is the one activated longest ago, so an item in progress with no activation date has no age.
            var inProgress = await FlowWorkItems.InProgress(owner._workDbContext.WorkItems.Where(w => w.TeamId == teamId))
                .CountAsync(cancellationToken);

            return MetricValue.NoValue(code, inProgress switch
            {
                0 => "Nothing is in progress.",
                1 => "The one item in progress has no activation date.",
                _ => $"None of the {inProgress} items in progress has an activation date.",
            });
        }

        private async Task<TeamReportCalendar> Calendar(CancellationToken cancellationToken) =>
            _calendar ??= await TeamReportCalendar.Load(owner._dispatcher, owner._systemCalendar, teamId, cancellationToken);
    }
}
