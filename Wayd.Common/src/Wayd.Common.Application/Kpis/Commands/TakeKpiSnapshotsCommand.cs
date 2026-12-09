using Wayd.Common.Application.Kpis.Metrics;
using Wayd.Common.Application.Persistence;
using Wayd.Common.Domain.Kpis;

namespace Wayd.Common.Application.Kpis.Commands;

/// <summary>
/// The recurring snapshot pass: for every open metric-sourced KPI, takes the due values not yet taken — the latest, and
/// any missed since its last computed value — and settles every provisional value whose settle period has passed.
/// </summary>
/// <remarks>
/// Run by the background job as the system, so it asks no subject type who may change the KPIs. Each KPI is saved on
/// its own: one that cannot be measured or saved is logged and left for the next run, without holding up the rest.
/// The run fails once every KPI has been tried when any of them failed, so the job shows it did not do all its work.
/// </remarks>
public sealed record TakeKpiSnapshotsCommand : ICommand<KpiSnapshotRun>;

/// <summary>Walks the metric-sourced KPIs one at a time.</summary>
public sealed class TakeKpiSnapshotsCommandHandler(
    IKpisDbContext dbContext,
    KpiSnapshotter snapshotter,
    ILogger<TakeKpiSnapshotsCommandHandler> logger)
    : ICommandHandler<TakeKpiSnapshotsCommand, KpiSnapshotRun>
{
    private readonly IKpisDbContext _dbContext = dbContext;
    private readonly KpiSnapshotter _snapshotter = snapshotter;
    private readonly ILogger<TakeKpiSnapshotsCommandHandler> _logger = logger;

    public async Task<Result<KpiSnapshotRun>> Handle(TakeKpiSnapshotsCommand command, CancellationToken cancellationToken)
    {
        var ids = await _dbContext.Kpis
            .Where(k => k.Source == KpiSource.Metric && k.Status == KpiStatus.Active)
            .OrderBy(k => k.Key)
            .Select(k => k.Id)
            .ToListAsync(cancellationToken);

        var clock = await _snapshotter.Clock(cancellationToken);
        var total = KpiSnapshotRun.None;
        var failed = 0;

        foreach (var id in ids)
        {
            try
            {
                var kpi = await _dbContext.Kpis
                    .Include(k => k.Checkpoints)
                    .Include(k => k.Measurements)
                    .FirstOrDefaultAsync(k => k.Id == id, cancellationToken);
                if (kpi is null)
                    continue;

                var run = await _snapshotter.TakeDueAndSettle(kpi, clock, cancellationToken);
                if (run.IsFailure)
                {
                    failed++;
                    _dbContext.DiscardUnsavedChanges();
                    _logger.LogWarning("KPI {KpiKey} was not snapshotted: {Error}", kpi.Key, run.Error);
                    continue;
                }

                if (run.Value is { Recorded: > 0 } or { Settled: > 0 } or { Removed: > 0 })
                {
                    _dbContext.TouchKpi(kpi);
                    await _dbContext.SaveChangesAsync(cancellationToken);
                }

                total += run.Value;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // A save colliding with a person's change, or a metric query timing out: the next run takes what this
                // one could not, and the KPIs after this one are still tried.
                failed++;
                _dbContext.DiscardUnsavedChanges();
                _logger.LogWarning(ex, "KPI {KpiId} was not snapshotted", id);
            }
        }

        _logger.LogInformation(
            "KPI snapshots: {KpiCount} KPIs, {Recorded} recorded, {NoValue} without a value, {Settled} settled, {Removed} removed, {Failed} failed",
            ids.Count, total.Recorded, total.NoValue, total.Settled, total.Removed, failed);

        return failed == 0
            ? total
            : Result.Failure<KpiSnapshotRun>($"{failed} of {ids.Count} KPIs could not be snapshotted; the log names each one and why.");
    }
}
