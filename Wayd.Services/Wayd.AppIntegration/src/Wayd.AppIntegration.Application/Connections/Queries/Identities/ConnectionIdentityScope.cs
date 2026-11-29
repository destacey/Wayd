using Wayd.Common.Domain.AppIntegrations;

namespace Wayd.AppIntegration.Application.Connections.Queries.Identities;

/// <summary>
/// Works out which identity mappings a connection's People tab shows and decides: those of the outside system the
/// connection is linked to, shared with every other connection to it.
/// </summary>
internal static class ConnectionIdentityScope
{
    /// <summary>
    /// The scope of <paramref name="connectionId"/>, or null when there is no such connection. A connection not yet
    /// linked to its outside system reaches only the mappings it recorded itself.
    /// </summary>
    public static async Task<ExternalIdentityScope?> Resolve(
        IAppIntegrationDbContext dbContext, Guid connectionId, CancellationToken cancellationToken)
    {
        var connection = await dbContext.Connections
            .Where(c => c.Id == connectionId)
            .Select(c => new { c.Connector, c.ExternalSystemId })
            .FirstOrDefaultAsync(cancellationToken);
        if (connection is null)
            return null;

        var systemId = connection.ExternalSystemId is { } externalSystemId
            ? await dbContext.ExternalSystems
                .Where(s => s.Id == externalSystemId)
                .Select(s => s.SystemId)
                .FirstOrDefaultAsync(cancellationToken)
            : null;

        return new ExternalIdentityScope(connection.Connector, systemId, connectionId);
    }
}
