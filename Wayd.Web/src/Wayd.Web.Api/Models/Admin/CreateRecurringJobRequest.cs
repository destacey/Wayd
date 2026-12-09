namespace Wayd.Web.Api.Models.Admin;

/// <summary>Registers a background job to run on a cron schedule, or replaces the schedule of the recurring job with the same <c>jobId</c>.</summary>
public class CreateRecurringJobRequest
{
    /// <summary>Id for the recurring job. Registering with an id that already exists replaces that job.</summary>
    public string JobId { get; set; } = default!;

    /// <summary>Id of the job type to run, from the background job types list; the type must be schedulable or the request is rejected.</summary>
    public int JobTypeId { get; set; }

    /// <summary>Cron expression for the schedule, evaluated in UTC (for example <c>0 2 * * *</c> for 02:00 every day).</summary>
    public string CronExpression { get; set; } = default!;
}
