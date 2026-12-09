using Wayd.Common.Application.BackgroundJobs;

namespace Wayd.Web.Api.Models.Admin.BackgroundJobs;

/// <summary>A worker process polling for jobs. A stale heartbeat indicates a wedged or stopped worker.</summary>
public class JobServerResponse
{
    /// <summary>The server's name, unique among running servers; a processing job's <c>serverName</c> refers to it.</summary>
    public string Name { get; set; } = default!;

    /// <summary>Number of jobs the server can run at the same time.</summary>
    public int WorkerCount { get; set; }

    /// <summary>Names of the queues the server takes jobs from.</summary>
    public List<string> Queues { get; set; } = [];

    /// <summary>When the server started.</summary>
    public Instant? StartedAt { get; set; }

    /// <summary>When the server last reported in. A heartbeat that has stopped advancing means the server is wedged or gone.</summary>
    public Instant? Heartbeat { get; set; }

    internal static JobServerResponse From(JobServerDto server) => new()
    {
        Name = server.Name,
        WorkerCount = server.WorkerCount,
        Queues = [.. server.Queues],
        StartedAt = server.StartedAt,
        Heartbeat = server.Heartbeat,
    };
}
