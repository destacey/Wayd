namespace Wayd.Common.Application.Interfaces.ExternalWork;

/// <summary>
/// The work items one read of an external system found, and the moment the read reflects. The items arrive a batch
/// at a time, so a caller holds only the batch it is working on.
/// </summary>
/// <param name="Count">
/// How many items the read found. The batches can hold fewer, when an item is deleted before its batch is read.
/// </param>
/// <param name="AsOf">
/// When the external system ran the query that found the items: every change made before it is in the read. Null
/// when the system did not say, and only the items' own change times are known.
/// </param>
/// <param name="Batches">
/// The items, read from the external system as each batch is taken. Enumerate it once; a batch the system refuses
/// throws <see cref="ExternalWorkItemsReadException"/> from the enumeration.
/// </param>
public sealed record ExternalWorkItemsRead(int Count, Instant? AsOf, IAsyncEnumerable<IReadOnlyList<IExternalWorkItem>> Batches);
