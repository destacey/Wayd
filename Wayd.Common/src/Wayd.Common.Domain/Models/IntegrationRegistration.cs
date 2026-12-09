namespace Wayd.Common.Domain.Models;

/// <summary>
/// Pairs an external system's id for a record with the internal record's id and state.
/// </summary>
/// <typeparam name="TE">The type of the external id.</typeparam>
/// <typeparam name="TI">The type of the internal id.</typeparam>
/// <param name="ExternalId">The record's id in the external system.</param>
/// <param name="IntegrationState">The internal record's id and whether it is active.</param>
public sealed record IntegrationRegistration<TE, TI>(TE ExternalId, IntegrationState<TI> IntegrationState);
