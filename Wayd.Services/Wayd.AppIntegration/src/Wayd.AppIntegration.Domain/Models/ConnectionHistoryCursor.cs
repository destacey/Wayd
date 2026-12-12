namespace Wayd.AppIntegration.Domain.Models;

/// <summary>
/// Where a connection's work item history stream left off, for a source that reads every workspace's
/// history in one stream: the next sync resumes after it. Sync bookkeeping, not a fact about the
/// connection, so it raises no event.
/// </summary>
/// <remarks>
/// Saved after the batch it ends was applied. A sync that stops between the two reads that batch again,
/// and the revisions it already stored are skipped.
/// </remarks>
public sealed class ConnectionHistoryCursor
{
    private ConnectionHistoryCursor() { }

    /// <summary>The connection whose stream this is.</summary>
    public Guid ConnectionId { get; private init; }

    /// <summary>The source's opaque token for where the stream left off.</summary>
    public string Watermark { get; private set; } = null!;

    /// <summary>When a sync last moved the cursor.</summary>
    public Instant UpdatedOn { get; private set; }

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
