using Wayd.Common.Application.BackgroundJobs;

namespace Wayd.Web.Api.Models.Admin.BackgroundJobs;

/// <summary>A registered recurring job.</summary>
public class RecurringJobResponse
{
    /// <summary>The recurring job's id, chosen when it was registered; registering again with the same id replaces it.</summary>
    public string Id { get; set; } = default!;

    /// <summary>The cron expression the job runs on, evaluated in UTC.</summary>
    public string? Cron { get; set; }

    /// <summary>The queue each run is placed on.</summary>
    public string? Queue { get; set; }

    /// <summary>Null when the stored invocation data no longer resolves to a loadable method; <c>Error</c> carries the reason.</summary>
    public string? Type { get; set; }

    /// <summary>Name of the method each run invokes; null when the stored invocation data no longer resolves.</summary>
    public string? Action { get; set; }

    /// <summary>When the job was last triggered; null if it has never run.</summary>
    public Instant? LastExecution { get; set; }

    /// <summary>When the job is next due to be triggered; null when the schedule cannot be evaluated.</summary>
    public Instant? NextExecution { get; set; }

    /// <summary>Id of the job the last trigger created, for fetching that run's detail.</summary>
    public string? LastJobId { get; set; }

    /// <summary>Current state of the job the last trigger created, such as Succeeded or Failed.</summary>
    public string? LastJobState { get; set; }

    /// <summary>Why the stored cron expression or invocation data could not be read; null when the job is healthy.</summary>
    public string? Error { get; set; }

    internal static RecurringJobResponse From(RecurringJobDto job) => new()
    {
        Id = job.Id,
        Cron = job.Cron,
        Queue = job.Queue,
        Type = job.Type,
        Action = job.Action,
        LastExecution = job.LastExecution,
        NextExecution = job.NextExecution,
        LastJobId = job.LastJobId,
        LastJobState = job.LastJobState,
        Error = job.Error,
    };
}
