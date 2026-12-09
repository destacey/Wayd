using Wayd.Common.Application.BackgroundJobs;

namespace Wayd.Web.Api.Models.Admin.BackgroundJobs;

/// <summary>A job as it appears in a list.</summary>
public class JobSummaryResponse
{
    /// <summary>The job's id in the background job scheduler; use it to fetch the job's detail.</summary>
    public string Id { get; set; } = default!;

    /// <summary>The job's state, matching the list it was requested from: Enqueued, Scheduled, Processing, Succeeded, Failed or Deleted.</summary>
    public string State { get; set; } = default!;

    /// <summary>Name of the class that declares the job method, without its namespace; "Unknown" when the job's invocation data no longer resolves.</summary>
    public string Type { get; set; } = default!;

    /// <summary>Namespace of the class that declares the job method; "Unknown" when the job's invocation data no longer resolves.</summary>
    public string Namespace { get; set; } = default!;

    /// <summary>Name of the method the job invokes; "Unknown" when the job's invocation data no longer resolves.</summary>
    public string Action { get; set; } = default!;

    /// <summary>The timestamp that matters for the requested state; <c>TimestampLabel</c> names it.</summary>
    public Instant? Timestamp { get; set; }

    /// <summary>What <c>timestamp</c> measures for this state, suitable as a column header: Enqueued, Runs At, Started, Succeeded, Failed or Deleted.</summary>
    public string? TimestampLabel { get; set; }

    /// <summary>Type of the exception that ended the attempt. Set for failed jobs only.</summary>
    public string? ExceptionType { get; set; }

    /// <summary>Message of the exception that ended the attempt. Set for failed jobs only.</summary>
    public string? ExceptionMessage { get; set; }

    /// <summary>
    /// The scheduler server running the job, matching a server's <c>name</c> from the servers endpoint.
    /// Set for processing jobs only.
    /// </summary>
    public string? ServerName { get; set; }

    /// <summary>When the successful run began. Set for succeeded jobs only.</summary>
    public Instant? StartedAt { get; set; }

    /// <summary>
    /// How long the successful run took, in milliseconds, excluding time spent waiting in the queue.
    /// Set for succeeded jobs only.
    /// </summary>
    public long? DurationMilliseconds { get; set; }

    internal static JobSummaryResponse From(JobSummaryDto job) => new()
    {
        Id = job.Id,
        State = job.State,
        Type = job.Type,
        Namespace = job.Namespace,
        Action = job.Action,
        Timestamp = job.Timestamp,
        TimestampLabel = job.TimestampLabel,
        ExceptionType = job.ExceptionType,
        ExceptionMessage = job.ExceptionMessage,
        ServerName = job.ServerName,
        StartedAt = job.StartedAt,
        DurationMilliseconds = job.DurationMilliseconds,
    };
}
