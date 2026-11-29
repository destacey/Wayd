using System.Linq.Expressions;
using Wayd.Common.Domain.Enums.AppIntegrations;

namespace Wayd.Common.Domain.AppIntegrations;

/// <summary>
/// The outside system a connection reaches, as far as its identity mappings are concerned: the mappings it reads and
/// writes are that system's, shared with every other connection to it.
/// </summary>
/// <param name="Connector">The kind of outside system.</param>
/// <param name="SystemId">
/// The outside system's own id, such as the Azure DevOps organization id. Null while the connection has not learned
/// it, when the connection reaches only the mappings it surfaced itself and has not yet keyed.
/// </param>
/// <param name="ConnectionId">The connection doing the reading or writing.</param>
public sealed record ExternalIdentityScope(Connector Connector, string? SystemId, Guid ConnectionId)
{
    /// <summary>The outside system's id with surrounding space removed, or null when it is not known.</summary>
    public string? SystemId { get; init; } = string.IsNullOrWhiteSpace(SystemId) ? null : SystemId.Trim();

    /// <summary>
    /// Matches the system's mappings, and the mappings this connection surfaced before they were keyed by system.
    /// Translatable by EF; the database compares system ids without regard to case.
    /// </summary>
    public Expression<Func<ExternalIdentityMapping, bool>> Includes()
    {
        var connector = Connector;
        var systemId = SystemId;
        var connectionId = ConnectionId;

        return systemId is null
            ? m => m.SystemId == null && m.ConnectionId == connectionId
            : m => (m.Connector == connector && m.SystemId == systemId) || (m.SystemId == null && m.ConnectionId == connectionId);
    }
}
