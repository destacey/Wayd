using Wayd.Common.Application.Interfaces.ExternalWork;

namespace Wayd.Integrations.Abstractions;

/// <summary>
/// One batch of a connection's work item revisions, across every workspace it syncs, returned by
/// <see cref="IWorkItemSource.GetConnectionWorkItemHistory"/>.
/// </summary>
/// <param name="Revisions">The revisions in this batch, in the order the source returned them.</param>
/// <param name="NextWatermark">
/// The opaque token to pass on the next call, to continue after this batch. Wayd stores it once the
/// batch is applied and never interprets it.
/// </param>
/// <param name="IsLastBatch">Whether the source has nothing more to return for now.</param>
public sealed record ConnectionHistoryBatch(
    IReadOnlyList<ConnectionWorkItemRevision> Revisions,
    string? NextWatermark,
    bool IsLastBatch);

/// <summary>A work item revision with the workspace it was made in.</summary>
/// <param name="Revision">The revision.</param>
/// <param name="WorkspaceId">
/// The Wayd workspace of the part of the external system the revision was made in, such as its
/// Azure DevOps project; null when that part is not among the workspaces the source was given.
/// </param>
public sealed record ConnectionWorkItemRevision(
    IExternalWorkItemRevision Revision,
    Guid? WorkspaceId);

/// <summary>Where a connection's history read starts.</summary>
/// <param name="Watermark">The watermark a previous batch returned; when given, <paramref name="StartAt"/> is ignored.</param>
/// <param name="StartAt">
/// Without a watermark, the earliest change to read; null with no watermark either reads from the
/// connection's first revision.
/// </param>
public sealed record ConnectionHistoryPosition(string? Watermark, Instant? StartAt)
{
    /// <summary>The connection's first revision.</summary>
    public static ConnectionHistoryPosition FromStart { get; } = new(null, null);
}
