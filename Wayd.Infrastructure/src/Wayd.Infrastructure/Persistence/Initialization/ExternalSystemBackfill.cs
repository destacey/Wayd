using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Wayd.AppIntegration.Application.Connections.ExternalSystems;
using Wayd.AppIntegration.Domain.Interfaces;
using Wayd.Common.Domain.AppIntegrations;
using Wayd.Common.Domain.Enums.AppIntegrations;

namespace Wayd.Infrastructure.Persistence.Initialization;

/// <summary>
/// Ties every syncable connection that knows its system id, deleted ones included, to its
/// <see cref="ExternalSystem"/>, creating the systems it needs, keys their identity mappings by that system, and brings
/// every system's link templates up to date with the shapes Wayd knows. Runs on every boot and finds nothing once
/// every connection is linked, every mapping keyed and every system current.
/// </summary>
/// <remarks>
/// Done in code rather than in a migration because Entra and Workday system ids live in the encrypted
/// <c>Configuration</c> column, which SQL cannot read.
/// </remarks>
internal sealed class ExternalSystemBackfill
{
    private readonly WaydDbContext _dbContext;
    private readonly IExternalSystemLinker _linker;
    private readonly IDateTimeProvider _dateTimeProvider;
    private readonly ILogger<ExternalSystemBackfill> _logger;

    public ExternalSystemBackfill(
        WaydDbContext dbContext,
        IExternalSystemLinker linker,
        IDateTimeProvider dateTimeProvider,
        ILogger<ExternalSystemBackfill> logger)
    {
        _dbContext = dbContext;
        _linker = linker;
        _dateTimeProvider = dateTimeProvider;
        _logger = logger;
    }

    /// <summary>
    /// Links the connections that are not yet linked and saves them together. Never stops startup: a connection
    /// that cannot be linked is logged and skipped, and a failed run is logged and tried again on the next boot.
    /// </summary>
    public async Task Run(CancellationToken cancellationToken)
    {
        try
        {
            await LinkUnlinked(cancellationToken);
            await KeyIdentityMappings(cancellationToken);
            await RefreshLinkTemplates(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "ExternalSystemBackfill: unable to link connections to their outside systems; the next boot tries again.");
        }
    }

    private async Task LinkUnlinked(CancellationToken cancellationToken)
    {
        // Filtered by connector in SQL so connections that sync nothing are never loaded and decrypted.
        var syncing = Enum.GetValues<Connector>()
            .Where(c => c.HasCapability(ConnectorCapability.WorkItems) || c.HasCapability(ConnectorCapability.People))
            .ToList();

        var unlinked = await _dbContext.Connections
            .IgnoreQueryFilters()
            .Where(c => c.ExternalSystemId == null && syncing.Contains(c.Connector))
            .ToListAsync(cancellationToken);

        var candidates = unlinked
            .Where(c => c is ISyncableConnection { SystemId: not null and not "" })
            .ToList();
        if (candidates.Count == 0)
            return;

        var timestamp = _dateTimeProvider.Now;
        var linked = 0;
        foreach (var connection in candidates)
        {
            var result = await _linker.Link(connection, EventActor.System, timestamp, cancellationToken);
            if (result.IsFailure)
            {
                _logger.LogWarning("ExternalSystemBackfill: unable to link connection {ConnectionId} to its outside system. {Error}", connection.Id, result.Error);
                continue;
            }

            linked++;
        }

        var saved = await _linker.Save(cancellationToken);
        if (saved.IsFailure)
        {
            _logger.LogWarning("ExternalSystemBackfill: {Error}", saved.Error);
            return;
        }

        _logger.LogInformation("ExternalSystemBackfill: linked {Count} connection(s) to their outside systems.", linked);
    }

    /// <summary>
    /// Keys each identity mapping not yet keyed by outside system by the system its connection is linked to, deleted
    /// connections included, and merges the mappings two connections to one system each hold for the same person.
    /// A mapping whose connection is not linked waits for the connection's next sync, or the next boot.
    /// </summary>
    private async Task KeyIdentityMappings(CancellationToken cancellationToken)
    {
        const int batchSize = 1000;

        var unkeyedConnectionIds = await _dbContext.ExternalIdentityMappings
            .Where(m => m.SystemId == null)
            .Select(m => m.ConnectionId)
            .Distinct()
            .ToListAsync(cancellationToken);
        if (unkeyedConnectionIds.Count == 0)
            return;

        var linked = await _dbContext.Connections
            .IgnoreQueryFilters()
            .Where(c => unkeyedConnectionIds.Contains(c.Id) && c.ExternalSystemId != null)
            .Join(_dbContext.ExternalSystems, c => c.ExternalSystemId, s => s.Id,
                (c, s) => new { ConnectionId = c.Id, s.Connector, s.SystemId })
            .ToListAsync(cancellationToken);
        if (linked.Count == 0)
            return;

        var timestamp = _dateTimeProvider.Now;
        var merges = new List<(string SystemId, ExternalIdentityMappingMergeResult Result)>();

        foreach (var system in linked.GroupBy(c => (c.Connector, c.SystemId)))
        {
            var connectionIds = system.Select(c => c.ConnectionId).ToList();
            var (connector, systemId) = system.Key;

            var mappings = await _dbContext.ExternalIdentityMappings
                .Where(m => m.SystemId == null && connectionIds.Contains(m.ConnectionId))
                .ToListAsync(cancellationToken);

            var externalIds = mappings.Select(m => m.ExternalId).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            foreach (var batch in externalIds.Chunk(batchSize))
            {
                mappings.AddRange(await _dbContext.ExternalIdentityMappings
                    .Where(m => m.Connector == connector && m.SystemId == systemId && batch.Contains(m.ExternalId))
                    .ToListAsync(cancellationToken));
            }

            merges.Add((systemId, ExternalIdentityMappingKeying.Merge(mappings, EventActor.System, timestamp)));
        }

        await using var unitOfWork = await _dbContext.BeginUnitOfWork(cancellationToken);

        // The merged-away rows are deleted before the kept ones take the system's key (see ExternalIdentityMappingKeying).
        var merged = merges.Sum(m => m.Result.Merged.Count);
        if (merged > 0)
        {
            _dbContext.ExternalIdentityMappings.RemoveRange(merges.SelectMany(m => m.Result.Merged));
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        var keyed = merges.Sum(m => ExternalIdentityMappingKeying.AssignSystem(m.Result.Kept, m.SystemId, EventActor.System, timestamp).Count);
        if (keyed > 0)
            await _dbContext.SaveChangesAsync(cancellationToken);

        await unitOfWork.CommitAsync(cancellationToken);

        if (keyed == 0 && merged == 0)
            return;

        _logger.LogInformation("ExternalSystemBackfill: keyed {Keyed} identity mapping(s) by their outside system and merged {Merged} duplicate(s).", keyed, merged);
    }

    /// <summary>
    /// Refreshes each system with its own name and base URL, which recomputes its link templates; only a system whose
    /// templates changed raises an event and is written.
    /// </summary>
    private async Task RefreshLinkTemplates(CancellationToken cancellationToken)
    {
        var systems = await _dbContext.ExternalSystems.ToListAsync(cancellationToken);

        var timestamp = _dateTimeProvider.Now;
        foreach (var system in systems)
        {
            system.UpdateDetails(system.Name, system.BaseUrl, EventActor.System, timestamp);
        }

        var refreshed = systems.Count(s => s.DomainEvents.Count > 0);
        if (refreshed == 0)
            return;

        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("ExternalSystemBackfill: refreshed the link templates of {Count} outside system(s).", refreshed);
    }
}
