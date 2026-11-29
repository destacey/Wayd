using System.Linq.Expressions;
using Wayd.Common.Application.BackgroundJobs;
using Wayd.Web.Api.Interfaces;

namespace Wayd.Web.Api.Services;

/// <summary>
/// Schedules the maintenance a deployment depends on, so that it runs without an admin having to know it
/// exists. Today that is the import stall sweep — the only thing that ends a run whose worker died before
/// it could record the failure, and the only thing that republishes a run whose message never arrived —
/// the import retention sweep, the only thing that discards the copy of each uploaded file once its
/// run is old enough that nobody will retry it, the notification retention sweep, the only thing that
/// keeps notifications from growing without end, the attachment sweep, the only thing that deletes
/// images uploaded into a form that was never saved, and the employee access end, the only thing that
/// deactivates an employee no people sync manages, and the KPI snapshots, the only thing that records and settles
/// the values of KPIs computed from a metric.
/// </summary>
/// <remarks>
/// Each is added only when absent, and matched on the method rather than an id, so a schedule an admin
/// already made under a name of their own keeps its cron and is not joined by a second. Deleting one only
/// lasts until the next start.
/// <para>
/// It also removes schedules for jobs that no longer exist. A recurring registration outlives the method
/// it names, and one for a removed method fails on every trigger until someone deletes it by hand.
/// </para>
/// </remarks>
public static class DefaultRecurringJobs
{
    public const string ImportStallRecoveryJobId = "import-stall-recovery";
    public const string ImportRetentionSweepJobId = "import-retention-sweep";
    public const string NotificationRetentionSweepJobId = "notification-retention-sweep";
    public const string AttachmentSweepJobId = "attachment-sweep";
    public const string EmployeeAccessEndJobId = "employee-access-end";
    public const string KpiSnapshotsJobId = "kpi-snapshots";

    // Its grace periods are 15 and 30 minutes, so checking every five keeps the wait close to them.
    private const string ImportStallRecoveryCron = "*/5 * * * *";

    // The window is 30 days, so a payload cleared a day late is nothing; once a night, off the working
    // day, is plenty.
    private const string ImportRetentionSweepCron = "0 3 * * *";

    // The window is 90 days; nightly, half an hour after the import sweep to stagger the two.
    private const string NotificationRetentionSweepCron = "30 3 * * *";

    // Uploads are kept 24 hours unclaimed; hourly keeps an abandoned one from lingering much past that.
    private const string AttachmentSweepCron = "15 * * * *";

    // Access ends at midnight in the system time zone, which a UTC schedule cannot name; hourly ends it
    // within the hour whatever the zone.
    private const string EmployeeAccessEndCron = "45 * * * *";

    // A snapshot day is over at midnight in the system time zone, which a UTC schedule cannot name; hourly takes
    // it within the hour whatever the zone, and a run with nothing due loads each metric KPI and writes nothing.
    private const string KpiSnapshotsCron = "20 * * * *";

    // Methods removed from IJobManager that a deployment may still have scheduled. An entry can be dropped
    // once every deployment has started at least once with it in place.
    private static readonly string[] _retiredActions =
    [
        "RunSyncTeamsWithGraphTables",
    ];

    private static readonly (string JobId, string Action, string Cron, Func<IJobManager, Expression<Func<Task>>> MethodCall)[] _defaults =
    [
        (ImportStallRecoveryJobId, nameof(IJobManager.RunImportStallRecovery), ImportStallRecoveryCron,
            jobManager => () => jobManager.RunImportStallRecovery(CancellationToken.None)),
        (ImportRetentionSweepJobId, nameof(IJobManager.RunImportRetentionSweep), ImportRetentionSweepCron,
            jobManager => () => jobManager.RunImportRetentionSweep(CancellationToken.None)),
        (NotificationRetentionSweepJobId, nameof(IJobManager.RunNotificationRetentionSweep), NotificationRetentionSweepCron,
            jobManager => () => jobManager.RunNotificationRetentionSweep(CancellationToken.None)),
        (AttachmentSweepJobId, nameof(IJobManager.RunAttachmentSweep), AttachmentSweepCron,
            jobManager => () => jobManager.RunAttachmentSweep(CancellationToken.None)),
        (EmployeeAccessEndJobId, nameof(IJobManager.RunEmployeeAccessEnd), EmployeeAccessEndCron,
            jobManager => () => jobManager.RunEmployeeAccessEnd(CancellationToken.None)),
        (KpiSnapshotsJobId, nameof(IJobManager.RunKpiSnapshots), KpiSnapshotsCron,
            jobManager => () => jobManager.RunKpiSnapshots(CancellationToken.None)),
    ];

    public static void EnsureDefaultRecurringJobs(this IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var jobService = scope.ServiceProvider.GetRequiredService<IJobService>();
        var jobManager = scope.ServiceProvider.GetRequiredService<IJobManager>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(DefaultRecurringJobs));

        foreach (var action in _retiredActions)
        {
            foreach (var jobId in jobService.RemoveRecurringJobsInvoking(action))
            {
                logger.LogInformation("Removed recurring job {JobId}: it invokes {Action}, which no longer exists", jobId, action);
            }
        }

        var scheduledActions = jobService.GetRecurringJobs()
            .Select(j => j.Action)
            .ToHashSet(StringComparer.Ordinal);

        foreach (var (jobId, action, cron, methodCall) in _defaults)
        {
            if (scheduledActions.Contains(action))
                continue;

            jobService.AddOrUpdate(jobId, methodCall(jobManager), () => cron);
        }
    }
}
