namespace Wayd.Common.Application.BackgroundJobs;

/// <summary>
/// A background job currently being processed by the job scheduler. Returned by the running jobs endpoint.
/// </summary>
public record BackgroundJobDto
{
    /// <summary>The scheduler's id for the job.</summary>
    public required string Id { get; set; }

    /// <summary>Running when the job is in the processing state, otherwise Not Running.</summary>
    public required string Status { get; set; }

    /// <summary>Namespace of the .NET type the job runs, or Unknown.</summary>
    public required string Namespace { get; set; }

    /// <summary>Name of the .NET type the job runs.</summary>
    public required string Type { get; set; }

    /// <summary>Name of the method the job invokes on <c>type</c>.</summary>
    public required string Action { get; set; } 

    /// <summary>Whether the scheduler reports the job as in its processing state.</summary>
    public bool InProcessingState { get; set; }

    /// <summary>When the job started processing; null when the scheduler has not recorded a start.</summary>
    public Instant? StartedAt { get; set; }
}
