using Wayd.Common.Domain.Interfaces.AppIntegrations;

namespace Wayd.Common.Application.Requests.AppIntegration;

/// <summary>
/// The current state of one outside system, or null when it no longer exists. Read by a module that keeps a copy of
/// each system when an event reaches it for a system it has no copy of.
/// </summary>
public sealed record GetSimpleExternalSystemQuery(Guid Id) : IQuery<ISimpleExternalSystem?>;

/// <summary>
/// The current state of every outside system, read by the job that brings each module's copies back in line.
/// </summary>
public sealed record GetSimpleExternalSystemsQuery() : IQuery<List<ISimpleExternalSystem>>;
