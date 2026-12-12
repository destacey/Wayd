namespace Wayd.AppIntegration.Domain.Models;

/// <summary>
/// Where a connection's work item history stream left off, for a source that reads every workspace's
/// history in one stream: the next sync resumes after it. Sync bookkeeping, not a fact about the
/// connection, so it raises no event.
/// </summary>
/// <remarks>
/// Saved after the batch it ends was applied. A sync that stops between the two reads that batch again,
/// and the revisions it already stored are skipped.
/// <para>
/// The stream holds a workspace's history only from when the workspace last read its own history through
/// to the end, so the cursor also records which workspaces it covers. One it does not cover, such as a
/// workspace just set up, resumed after a pause, or whose revisions the stream failed to store, reads its
/// own history until it is covered again; its own watermark stops while it is covered, so that read
/// reaches back to whatever the stream missed.
/// </para>
/// </remarks>
public sealed class ConnectionHistoryCursor
{
    private readonly List<Guid> _coveredWorkspaceIds = [];

    private ConnectionHistoryCursor() { }

    /// <summary>The connection whose stream this is.</summary>
    public Guid ConnectionId { get; private init; }

    /// <summary>The source's opaque token for where the stream left off.</summary>
    public string Watermark { get; private set; } = null!;

    /// <summary>When a sync last moved the cursor.</summary>
    public Instant UpdatedOn { get; private set; }

    /// <summary>The workspaces whose history the stream holds from where their own read stopped.</summary>
    public IReadOnlyList<Guid> CoveredWorkspaceIds => _coveredWorkspaceIds.AsReadOnly();

    /// <summary>Whether the stream holds the workspace's history, so it need not read its own.</summary>
    public bool Covers(Guid workspaceId) => _coveredWorkspaceIds.Contains(workspaceId);

    /// <summary>
    /// Records that the stream now holds these workspaces' history: each read its own through to the end
    /// at or after where the stream stood.
    /// </summary>
    public void Cover(IEnumerable<Guid> workspaceIds)
    {
        foreach (var id in workspaceIds)
        {
            if (!_coveredWorkspaceIds.Contains(id))
                _coveredWorkspaceIds.Add(id);
        }
    }

    /// <summary>
    /// Records that the stream no longer holds these workspaces' history: revisions it read for them were
    /// not stored, or they were left out of a sync, so each reads its own again.
    /// </summary>
    public void Uncover(IEnumerable<Guid> workspaceIds)
    {
        foreach (var id in workspaceIds)
            _coveredWorkspaceIds.Remove(id);
    }

    /// <summary>Starts the connection's stream at <paramref name="watermark"/>.</summary>
    public static ConnectionHistoryCursor Create(Guid connectionId, string watermark, Instant now) => new()
    {
        ConnectionId = Guard.Against.Default(connectionId, nameof(connectionId)),
        Watermark = Guard.Against.NullOrWhiteSpace(watermark, nameof(watermark)),
        UpdatedOn = now,
    };

    /// <summary>Moves the stream on to <paramref name="watermark"/>.</summary>
    public void Advance(string watermark, Instant now)
    {
        Watermark = Guard.Against.NullOrWhiteSpace(watermark, nameof(watermark));
        UpdatedOn = now;
    }
}
