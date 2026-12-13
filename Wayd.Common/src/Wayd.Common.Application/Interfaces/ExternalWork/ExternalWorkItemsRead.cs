namespace Wayd.Common.Application.Interfaces.ExternalWork;

/// <summary>The work items one read of an external system returned, and the moment the read reflects.</summary>
/// <param name="WorkItems">The items read.</param>
/// <param name="AsOf">
/// When the external system ran the query that found the items: every change made before it is in the read. Null
/// when the system did not say, and only the items' own change times are known.
/// </param>
public sealed record ExternalWorkItemsRead(List<IExternalWorkItem> WorkItems, Instant? AsOf);
