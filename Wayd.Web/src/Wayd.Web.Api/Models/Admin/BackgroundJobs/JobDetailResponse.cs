using Wayd.Common.Application.BackgroundJobs;

namespace Wayd.Web.Api.Models.Admin.BackgroundJobs;

/// <summary>
/// Full detail for one job, including the stack trace of the exception it last failed with.
/// </summary>
public class JobDetailResponse
{
    /// <summary>The job's id in the background job scheduler.</summary>
    public string Id { get; set; } = default!;

    /// <summary>The job's current state, the most recent entry in <c>history</c>: for example Enqueued, Scheduled, Processing, Succeeded, Failed or Deleted.</summary>
    public string State { get; set; } = default!;

    /// <summary>Name of the class that declares the job method, without its namespace; "Unknown" when the job's invocation data no longer resolves.</summary>
    public string Type { get; set; } = default!;

    /// <summary>Namespace of the class that declares the job method; "Unknown" when the job's invocation data no longer resolves.</summary>
    public string Namespace { get; set; } = default!;

    /// <summary>Name of the method the job invokes; "Unknown" when the job's invocation data no longer resolves.</summary>
    public string Action { get; set; } = default!;

    /// <summary>When the job was created. Null when the scheduler has no record of it.</summary>
    public Instant? CreatedAt { get; set; }

    /// <summary>When the job's record is purged from the scheduler. Null for jobs still in flight.</summary>
    public Instant? ExpiresAt { get; set; }

    /// <summary>The arguments the job method was invoked with, in parameter order, each as text ("null" for a null argument).</summary>
    public List<string> Arguments { get; set; } = [];

    /// <summary>Type of the exception the job last failed with. Set only when the job is in the Failed state.</summary>
    public string? ExceptionType { get; set; }

    /// <summary>Message of the exception the job last failed with. Set only when the job is in the Failed state.</summary>
    public string? ExceptionMessage { get; set; }

    /// <summary>Full stack trace of the exception the job last failed with. Set only when the job is in the Failed state.</summary>
    public string? ExceptionDetails { get; set; }

    /// <summary>State transitions, most recent first.</summary>
    public List<JobStateHistoryResponse> History { get; set; } = [];

    internal static JobDetailResponse From(JobDetailDto job) => new()
    {
        Id = job.Id,
        State = job.State,
        Type = job.Type,
        Namespace = job.Namespace,
        Action = job.Action,
        CreatedAt = job.CreatedAt,
        ExpiresAt = job.ExpiresAt,
        Arguments = [.. job.Arguments],
        ExceptionType = job.ExceptionType,
        ExceptionMessage = job.ExceptionMessage,
        ExceptionDetails = job.ExceptionDetails,
        History = [.. job.History.Select(JobStateHistoryResponse.From)],
    };
}

/// <summary>One state transition in a job's history, returned in a job's <c>history</c>.</summary>
public class JobStateHistoryResponse
{
    /// <summary>The state the job entered, such as Enqueued, Processing, Succeeded or Failed.</summary>
    public string State { get; set; } = default!;

    /// <summary>Why the job entered the state, as recorded by the scheduler; null when none was recorded.</summary>
    public string? Reason { get; set; }

    /// <summary>When the job entered the state.</summary>
    public Instant? ChangedAt { get; set; }

    internal static JobStateHistoryResponse From(JobStateHistoryDto history) => new()
    {
        State = history.State,
        Reason = history.Reason,
        ChangedAt = history.ChangedAt,
    };
}
