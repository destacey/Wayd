namespace Wayd.Common.Application.BackgroundJobs;

/// <summary>
/// The job lifecycle states background jobs can be listed by.
/// </summary>
/// <remarks>
/// Wayd's own vocabulary — the scheduler's state names are mapped to these in the
/// infrastructure layer and never reach the API contract.
/// </remarks>
public enum JobStateFilter
{
    /// <summary>Jobs currently being run by a worker.</summary>
    Processing = 0,

    /// <summary>Jobs waiting for a scheduled time before they are enqueued.</summary>
    Scheduled = 1,

    /// <summary>Jobs queued and waiting for a free worker.</summary>
    Enqueued = 2,

    /// <summary>Jobs whose last attempt threw an error.</summary>
    Failed = 3,

    /// <summary>Jobs that completed successfully.</summary>
    Succeeded = 4,

    /// <summary>Jobs that were deleted before completing.</summary>
    Deleted = 5,
}
