using Wayd.Common.Domain.Enums.AppIntegrations;

namespace Wayd.Common.Application.Requests.WorkManagement.Commands;

/// <summary>
/// Repoints work items attributed to one external identity at the employee its mapping currently names, or clears
/// them when the mapping names none. Raised when an admin maps, ignores or clears an identity, so the decision reaches
/// work already synced rather than only future syncs.
/// </summary>
/// <remarks>
/// Carries the identity rather than the decision: the handler reads the mapping when it runs, so a run that is late,
/// out of order or retried after a newer decision still applies the current one. Not a mapping id: a sync can merge
/// that mapping into another of the same person, and work items record only the external id, so every mapping of it
/// reaches the same rows.
/// </remarks>
/// <param name="Connector">The kind of outside system the identity belongs to; external ids are unique only within one.</param>
/// <param name="ExternalId">The external system's identity id, as stored on WorkItemsExtended.</param>
public sealed record RepointWorkItemAttributionCommand(Connector Connector, string ExternalId)
    : ICommand, ILongRunningRequest;
