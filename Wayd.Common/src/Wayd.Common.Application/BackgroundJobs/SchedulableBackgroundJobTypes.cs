namespace Wayd.Common.Application.BackgroundJobs;

/// <summary>
/// The job types that may be registered as recurring (cron) jobs. Every type can be run on demand; the
/// data-replication syncs are left out because the flows that change their data trigger them, not a clock.
/// </summary>
/// <remarks>
/// Derive both the recurring-job endpoint's expression switch and <see cref="BackgroundJobTypeDto.IsSchedulable"/>
/// from this set, never from a second list: a drift shows as a job type the form offers but the API rejects.
/// </remarks>
public static class SchedulableBackgroundJobTypes
{
    private static readonly HashSet<BackgroundJobType> _types =
    [
        BackgroundJobType.PeopleFullSync,
        BackgroundJobType.PeopleDiffSync,
        BackgroundJobType.WorkFullSync,
        BackgroundJobType.WorkDiffSync,
        BackgroundJobType.PortfolioRankRebalance,
        BackgroundJobType.ImportStallRecovery,
        BackgroundJobType.ImportRetentionSweep,
        BackgroundJobType.NotificationRetentionSweep,
        BackgroundJobType.AttachmentSweep,
        BackgroundJobType.EmployeeAccessEnd,
        BackgroundJobType.KpiSnapshots,
    ];

    public static bool Contains(BackgroundJobType jobType) => _types.Contains(jobType);
}
