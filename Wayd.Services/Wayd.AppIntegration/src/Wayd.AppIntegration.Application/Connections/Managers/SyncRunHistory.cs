namespace Wayd.AppIntegration.Application.Connections.Managers;

/// <summary>Maintains the history shared by work and people syncs.</summary>
internal static class SyncRunHistory
{
    /// <summary>Closes interrupted runs in the same save that records the new run.</summary>
    public static async Task Add(IAppIntegrationDbContext db, SyncRun run, CancellationToken cancellationToken)
    {
        // Hangfire serializes each sync job, and each connection belongs to just one of
        // those jobs. An earlier run of this connection cannot still be doing work.
        var interrupted = await db.SyncRuns
            .Where(r => r.ConnectionId == run.ConnectionId && r.Status == SyncRunStatus.Running)
            .ToListAsync(cancellationToken);

        foreach (var previous in interrupted)
            previous.MarkInterrupted(run.StartedAt);

        db.SyncRuns.Add(run);
    }
}
