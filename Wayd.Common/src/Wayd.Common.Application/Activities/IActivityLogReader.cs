using Wayd.Common.Application.Activities.Dtos;

namespace Wayd.Common.Application.Activities;

/// <summary>
/// Reads the business activity log of one tracked aggregate.
/// </summary>
/// <remarks>
/// A service rather than a standalone query so a domain module's own query handler can resolve and
/// authorize its record first, and then read the activity history within that record's security boundary.
/// </remarks>
public interface IActivityLogReader : IScopedService
{
    /// <summary>
    /// Reads one page of an aggregate's activity entries, newest first.
    /// </summary>
    /// <param name="aggregateId">The aggregate root identifier.</param>
    /// <param name="aggregateType">The aggregate type name to filter by; null for entries of any type.</param>
    /// <param name="paging">The page to read, already validated by the calling query; null for the first page at the default size.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<PagedResponse<ActivityLogDto>> Read(
        Guid aggregateId,
        string? aggregateType = null,
        PageRequest? paging = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads one page of an aggregate's activity entries together with those of its parts, newest first: records
    /// of another type that are part of it and keep their own history, such as a scoring model's versions. A part's
    /// entries are the record's own, not related ones.
    /// </summary>
    /// <param name="aggregateId">The aggregate root identifier.</param>
    /// <param name="aggregateType">The aggregate type name.</param>
    /// <param name="partType">The aggregate type name of its parts.</param>
    /// <param name="partIds">The identifiers of its parts.</param>
    /// <param name="paging">The page to read, already validated by the calling query; null for the first page at the default size.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<PagedResponse<ActivityLogDto>> ReadWithParts(
        Guid aggregateId,
        string aggregateType,
        string partType,
        IReadOnlyCollection<Guid> partIds,
        PageRequest? paging = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads one page of the aggregate's activity entries of the given event types only, newest first.
    /// </summary>
    /// <remarks>
    /// For a record whose history is read in tiers: the filter runs in the query, so the page and the total
    /// count only ever cover what the reader may see. Filtering a page afterwards would show short pages and
    /// a total that discloses how many entries were withheld.
    /// </remarks>
    /// <param name="aggregateId">The aggregate root identifier.</param>
    /// <param name="aggregateType">The aggregate type name.</param>
    /// <param name="eventTypes">The event type names the reader may see.</param>
    /// <param name="paging">The page to read, already validated by the calling query; null for the first page at the default size.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<PagedResponse<ActivityLogDto>> ReadEventTypes(
        Guid aggregateId,
        string aggregateType,
        IReadOnlyCollection<string> eventTypes,
        PageRequest? paging = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads one page of an aggregate's activity entries without those of the given event types, newest first. The
    /// total count leaves them out too, so it does not disclose that anything was withheld.
    /// </summary>
    /// <param name="aggregateId">The aggregate root identifier.</param>
    /// <param name="aggregateType">The aggregate type name.</param>
    /// <param name="hiddenEventTypes">The event type names the reader may not see.</param>
    /// <param name="paging">The page to read, already validated by the calling query; null for the first page at the default size.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<PagedResponse<ActivityLogDto>> ReadWithoutEventTypes(
        Guid aggregateId,
        string aggregateType,
        IReadOnlyCollection<string> hiddenEventTypes,
        PageRequest? paging = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads one page of an aggregate's activity entries, newest first, listing once a change that both the
    /// aggregate and a record it holds recorded: the held record's entry stays and the aggregate's own is left out,
    /// of the page and of the total count.
    /// </summary>
    /// <remarks>
    /// The two entries of one change share its timestamp. An entry of the aggregate's own with no counterpart is
    /// kept, so a change made before the held record raised events of its own is still listed.
    /// </remarks>
    /// <param name="aggregateId">The aggregate root identifier.</param>
    /// <param name="aggregateType">The aggregate type name.</param>
    /// <param name="repeatingEventType">The aggregate's event type that repeats a change to a held record.</param>
    /// <param name="heldType">The aggregate type name of the held records, whose entries name this aggregate as related.</param>
    /// <param name="paging">The page to read, already validated by the calling query; null for the first page at the default size.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<PagedResponse<ActivityLogDto>> ReadWithoutRepeats(
        Guid aggregateId,
        string aggregateType,
        string repeatingEventType,
        string heldType,
        PageRequest? paging = null,
        CancellationToken cancellationToken = default);
}
