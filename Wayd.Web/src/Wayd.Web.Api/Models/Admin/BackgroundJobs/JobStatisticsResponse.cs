using Wayd.Common.Application.BackgroundJobs;

namespace Wayd.Web.Api.Models.Admin.BackgroundJobs;

/// <summary>
/// Job counts, split by what the number measures. <c>Current</c> values agree with the
/// matching job list; <c>AllTime</c> values are running totals that outlive the job records.
/// </summary>
public class JobStatisticsResponse
{
    /// <summary>Counts of jobs that exist now; each agrees with the matching job list.</summary>
    public CurrentJobCountsResponse Current { get; set; } = new();

    /// <summary>Running totals since the job store was created; these keep counting after job records are purged, so they are not comparable with <c>current</c>.</summary>
    public AllTimeJobCountsResponse AllTime { get; set; } = new();

    internal static JobStatisticsResponse From(JobStatisticsDto statistics) => new()
    {
        Current = CurrentJobCountsResponse.From(statistics.Current),
        AllTime = AllTimeJobCountsResponse.From(statistics.AllTime),
    };
}

/// <summary>Counts of jobs that exist now. Each agrees with the matching job list.</summary>
public class CurrentJobCountsResponse
{
    /// <summary>Jobs waiting in a queue for a worker.</summary>
    public long Enqueued { get; set; }

    /// <summary>Jobs scheduled to be enqueued at a later time.</summary>
    public long Scheduled { get; set; }

    /// <summary>Jobs a worker is running now.</summary>
    public long Processing { get; set; }

    /// <summary>Jobs whose last attempt failed and that will not be retried automatically.</summary>
    public long Failed { get; set; }

    /// <summary>Succeeded jobs still retained; far fewer than the all-time <c>succeeded</c> total, which keeps counting after records are purged.</summary>
    public long Succeeded { get; set; }

    /// <summary>Deleted jobs still retained.</summary>
    public long Deleted { get; set; }

    /// <summary>Null when the storage provider does not compute it.</summary>
    public long? Retries { get; set; }

    /// <summary>Null when the storage provider does not compute it.</summary>
    public long? Awaiting { get; set; }

    /// <summary>Registered recurring jobs.</summary>
    public long Recurring { get; set; }

    /// <summary>Job servers currently registered with the scheduler.</summary>
    public long Servers { get; set; }

    internal static CurrentJobCountsResponse From(CurrentJobCountsDto counts) => new()
    {
        Enqueued = counts.Enqueued,
        Scheduled = counts.Scheduled,
        Processing = counts.Processing,
        Failed = counts.Failed,
        Succeeded = counts.Succeeded,
        Deleted = counts.Deleted,
        Retries = counts.Retries,
        Awaiting = counts.Awaiting,
        Recurring = counts.Recurring,
        Servers = counts.Servers,
    };
}

/// <summary>Running totals since the job store was created.</summary>
public class AllTimeJobCountsResponse
{
    /// <summary>Jobs that have ever succeeded, including those whose records have been purged.</summary>
    public long Succeeded { get; set; }

    /// <summary>Jobs that have ever been deleted, including those whose records have been purged.</summary>
    public long Deleted { get; set; }

    internal static AllTimeJobCountsResponse From(AllTimeJobCountsDto counts) => new()
    {
        Succeeded = counts.Succeeded,
        Deleted = counts.Deleted,
    };
}
