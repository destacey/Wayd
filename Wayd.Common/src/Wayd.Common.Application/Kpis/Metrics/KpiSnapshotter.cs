using Wayd.Common.Application.SystemSettings;
using Wayd.Common.Domain.Kpis;
using Wayd.Common.Domain.Settings;

namespace Wayd.Common.Application.Kpis.Metrics;

/// <summary>
/// Takes, backfills, settles and recalculates the values of metric-sourced KPIs through the <see cref="Kpi"/>
/// aggregate. It never saves: the caller does, once it has made every change for the KPI.
/// </summary>
/// <remarks>
/// <strong>A snapshot day is taken once it is over.</strong> The latest due day is the schedule's latest on or before
/// yesterday in the system time zone, so a value never describes a day still in progress.
/// <para>
/// <strong>No value, no measurement.</strong> When the metric has none for a day, the day is left as a gap; when it
/// no longer has one for a provisional value, settling removes it.
/// </para>
/// Public because Wolverine's generated handlers construct it.
/// </remarks>
public sealed class KpiSnapshotter(
    IEnumerable<IKpiMetric> metrics,
    ISettings<KpiMetricsSettings> settings,
    ISystemCalendar systemCalendar,
    IDateTimeProvider dateTimeProvider,
    ILogger<KpiSnapshotter> logger)
{
    /// <summary>
    /// The most snapshot days a backfill computes at once, in one request: three years of weekly values.
    /// </summary>
    public const int MaxBackfillDays = 156;

    /// <summary>The most missed snapshot days one run catches up on a KPI: a quarter of weekly values.</summary>
    public const int MaxCatchUpDays = 13;

    private readonly IReadOnlyDictionary<string, IKpiMetric> _metrics =
        metrics.ToDictionary(m => m.Descriptor.Code, StringComparer.OrdinalIgnoreCase);
    private readonly ISettings<KpiMetricsSettings> _settings = settings;
    private readonly ISystemCalendar _systemCalendar = systemCalendar;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;
    private readonly ILogger<KpiSnapshotter> _logger = logger;

    /// <summary>The day, moment and settle period every change in one run is judged by.</summary>
    public async Task<KpiSnapshotClock> Clock(CancellationToken cancellationToken)
    {
        var settings = await _settings.Get(cancellationToken);
        var today = await _systemCalendar.Today(cancellationToken);
        return new KpiSnapshotClock(today, _dateTimeProvider.Now, settings.SettleDays);
    }

    /// <summary>
    /// Takes the KPI's due snapshots that have not been taken, and settles every provisional value whose settle period
    /// has passed. The KPI must be loaded with its measurements.
    /// </summary>
    /// <remarks>
    /// The due snapshots are the latest one and, after a run was missed, those since the last value Wayd computed, up
    /// to <see cref="MaxCatchUpDays"/> of them. A KPI with no computed value yet takes only the latest: its history is
    /// computed by a backfill someone asks for, never by the job.
    /// </remarks>
    public async Task<Result<KpiSnapshotRun>> TakeDueAndSettle(Kpi kpi, KpiSnapshotClock clock, CancellationToken cancellationToken)
    {
        if (kpi.Metric is not { } source || kpi.Status != KpiStatus.Active)
            return KpiSnapshotRun.None;

        var run = KpiSnapshotRun.None;
        foreach (var due in DueDays(kpi, source.Schedule, clock))
        {
            var taken = await Record(kpi, due, clock, EventActor.System, cancellationToken);
            if (taken.IsFailure)
                return taken;
            run += taken.Value;
        }

        var settled = await Settle(kpi, clock, cancellationToken);
        return settled.IsFailure ? settled : run + settled.Value;
    }

    /// <summary>
    /// Computes a value for each snapshot day from <paramref name="from"/> (or the window's anchor, when later) through
    /// yesterday that has no measurement yet. Values whose settle period has passed are recorded final. The KPI must be
    /// loaded with its measurements.
    /// </summary>
    public async Task<Result<KpiSnapshotRun>> Backfill(Kpi kpi, LocalDate from, KpiSnapshotClock clock, EventActor actor, CancellationToken cancellationToken)
    {
        if (kpi.Metric is not { } source)
            return Result.Failure<KpiSnapshotRun>(KpiErrors.NotMetricSourced);

        if (kpi.Window.AnchorDate is { } anchor && from < anchor)
            from = anchor;

        var days = source.Schedule.DaysBetween(from, clock.Today.PlusDays(-1))
            .Where(d => !kpi.Measurements.Any(m => m.PeriodEnd == d))
            .ToList();
        if (days.Count > MaxBackfillDays)
            return Result.Failure<KpiSnapshotRun>(KpiMetricErrors.BackfillTooLong);

        var run = KpiSnapshotRun.None;
        foreach (var day in days)
        {
            var taken = await Record(kpi, day, clock, actor, cancellationToken);
            if (taken.IsFailure)
                return taken;
            run += taken.Value;
        }

        return run;
    }

    /// <summary>
    /// When Wayd last wrote the data behind each value it computed among <paramref name="measurements"/>, by
    /// measurement id. A measurement it never computed is left out, and so is every one when the KPI is no longer
    /// sourced from a metric or its metric is not available.
    /// </summary>
    /// <remarks>
    /// A metric that fails to answer shows nothing as stale rather than failing the read: staleness is a hint beside
    /// the KPI, never a reason it cannot be shown.
    /// </remarks>
    public async Task<IReadOnlyDictionary<Guid, Instant>> DataChangedAt(Kpi kpi, IReadOnlyList<KpiMeasurement> measurements, CancellationToken cancellationToken)
    {
        if (kpi.Metric is not { } source || !_metrics.TryGetValue(source.MetricCode, out var metric))
            return new Dictionary<Guid, Instant>();

        var computed = measurements.Where(m => m.ComputedAt is not null).ToList();
        if (computed.Count == 0)
            return new Dictionary<Guid, Instant>();

        var periods = computed.Select(m => new KpiPeriod(m.PeriodStart, m.PeriodEnd)).ToList();
        IReadOnlyList<Instant?> changed;
        try
        {
            changed = await metric.LastChanged(kpi.SubjectId, periods, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Metric {MetricCode} could not say when the data behind KPI {KpiId} last changed; staleness is not shown.", source.MetricCode, kpi.Id);
            return new Dictionary<Guid, Instant>();
        }

        // Answers out of step with the periods would pin each change on the wrong measurement.
        if (changed.Count != periods.Count)
        {
            _logger.LogWarning(
                "Metric {MetricCode} answered {AnswerCount} last-changed values for {PeriodCount} periods; staleness is not shown for KPI {KpiId}.",
                source.MetricCode, changed.Count, periods.Count, kpi.Id);
            return new Dictionary<Guid, Instant>();
        }

        var byMeasurement = new Dictionary<Guid, Instant>();
        for (var i = 0; i < computed.Count; i++)
        {
            if (changed[i] is { } at)
                byMeasurement[computed[i].Id] = at;
        }

        return byMeasurement;
    }

    /// <summary>What the KPI's metric computes now for the span a value as of <paramref name="asOf"/> covers.</summary>
    public async Task<Result<KpiMetricResult>> Compute(Kpi kpi, LocalDate asOf, CancellationToken cancellationToken)
    {
        if (kpi.Metric is not { } source)
            return Result.Failure<KpiMetricResult>(KpiErrors.NotMetricSourced);

        if (!_metrics.TryGetValue(source.MetricCode, out var metric))
            return Result.Failure<KpiMetricResult>(KpiMetricErrors.MetricUnavailable(source.MetricCode));

        // A metric is never measured at a point in time, so the zone that reads a moment's day plays no part.
        var period = kpi.Window.PeriodFor(KpiMeasurementTime.AsOfDate(asOf), DateTimeZone.Utc);
        if (period.IsFailure)
            return Result.Failure<KpiMetricResult>(period.Error);

        return await metric.Measure(kpi.SubjectId, period.Value, source.Sampling, cancellationToken);
    }

    private async Task<Result<KpiSnapshotRun>> Settle(Kpi kpi, KpiSnapshotClock clock, CancellationToken cancellationToken)
    {
        var due = kpi.Measurements
            .Where(m => m.State == KpiMeasurementState.Provisional && clock.IsSettled(m.PeriodEnd))
            .OrderBy(m => m.PeriodEnd)
            .ToList();

        var run = KpiSnapshotRun.None;
        foreach (var measurement in due)
        {
            var result = await Compute(kpi, measurement.PeriodEnd, cancellationToken);
            if (result.IsFailure)
                return Result.Failure<KpiSnapshotRun>(result.Error);

            var settled = kpi.SettleMeasurement(measurement.Id, result.Value.Value, clock.Today, clock.Now);
            if (settled.IsFailure)
                return Result.Failure<KpiSnapshotRun>(settled.Error);

            run += result.Value.Value is null && measurement.Source == KpiMeasurementSource.System
                ? KpiSnapshotRun.None with { Removed = 1 }
                : KpiSnapshotRun.None with { Settled = 1 };
        }

        return run;
    }

    private async Task<Result<KpiSnapshotRun>> Record(Kpi kpi, LocalDate asOf, KpiSnapshotClock clock, EventActor actor, CancellationToken cancellationToken)
    {
        var result = await Compute(kpi, asOf, cancellationToken);
        if (result.IsFailure)
            return Result.Failure<KpiSnapshotRun>(result.Error);

        if (result.Value.Value is not { } computed)
        {
            _logger.LogInformation("KPI {KpiKey} has no value as of {AsOf}: {Reason}", kpi.Key, asOf, result.Value.NoValueReason);
            return KpiSnapshotRun.None with { NoValue = 1 };
        }

        var state = clock.IsSettled(asOf) ? KpiMeasurementState.Final : KpiMeasurementState.Provisional;
        var recorded = kpi.RecordComputedMeasurement(asOf, computed, state, clock.Today, actor, clock.Now);

        return recorded.IsSuccess
            ? KpiSnapshotRun.None with { Recorded = 1 }
            : Result.Failure<KpiSnapshotRun>(recorded.Error);
    }

    private static IEnumerable<LocalDate> DueDays(Kpi kpi, KpiSnapshotSchedule schedule, KpiSnapshotClock clock)
    {
        var yesterday = clock.Today.PlusDays(-1);
        var lastComputed = kpi.Measurements.Where(m => m.IsComputed).Select(m => (LocalDate?)m.PeriodEnd).Max();

        IEnumerable<LocalDate> days = lastComputed is { } last
            ? schedule.DaysBetween(last.PlusDays(1), yesterday).TakeLast(MaxCatchUpDays)
            : [schedule.LatestOnOrBefore(yesterday)];

        return days.Where(d => IsWithinWindow(kpi, d) && !kpi.Measurements.Any(m => m.PeriodEnd == d)).ToList();
    }

    private static bool IsWithinWindow(Kpi kpi, LocalDate asOf) =>
        kpi.Window.AnchorDate is not { } anchor || asOf >= anchor;
}

/// <summary>
/// The day, moment and settle period a run judges every value by, read once so a run that crosses midnight treats
/// every KPI alike.
/// </summary>
/// <param name="Today">Today in the system time zone.</param>
/// <param name="Now">The moment the run computes at.</param>
/// <param name="SettleDays">How many days after its snapshot day a value is made final.</param>
public sealed record KpiSnapshotClock(LocalDate Today, Instant Now, int SettleDays)
{
    /// <summary>Whether a value as of <paramref name="asOf"/> has passed its settle period.</summary>
    public bool IsSettled(LocalDate asOf) => asOf.PlusDays(SettleDays) <= Today;
}

/// <summary>
/// What a snapshot run did to one or more KPIs.
/// </summary>
/// <param name="Recorded">Values computed and recorded.</param>
/// <param name="NoValue">Snapshot days the metric had no value for, left as gaps.</param>
/// <param name="Settled">Provisional values made final.</param>
/// <param name="Removed">Provisional values removed at settling because the metric no longer had a value.</param>
public sealed record KpiSnapshotRun(int Recorded, int NoValue, int Settled, int Removed)
{
    /// <summary>Nothing done.</summary>
    public static KpiSnapshotRun None { get; } = new(0, 0, 0, 0);

    /// <summary>The two runs' counts added together.</summary>
    public static KpiSnapshotRun operator +(KpiSnapshotRun a, KpiSnapshotRun b) =>
        new(a.Recorded + b.Recorded, a.NoValue + b.NoValue, a.Settled + b.Settled, a.Removed + b.Removed);
}

/// <summary>The failures computing a KPI's metric reports.</summary>
public static class KpiMetricErrors
{
    /// <summary>A metric code no module in this deployment computes.</summary>
    public static string MetricUnavailable(string code) => $"The metric '{code}' cannot be computed in this deployment.";

    /// <summary>A backfill over more snapshot days than one request computes.</summary>
    public static readonly string BackfillTooLong = $"A backfill can compute at most {KpiSnapshotter.MaxBackfillDays} values at once. Choose a later start date.";
}
