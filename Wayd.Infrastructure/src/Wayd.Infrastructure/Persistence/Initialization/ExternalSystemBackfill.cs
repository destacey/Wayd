using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Wayd.AppIntegration.Application.Connections.ExternalSystems;
using Wayd.AppIntegration.Domain.Interfaces;
using Wayd.Common.Domain.Enums.AppIntegrations;

namespace Wayd.Infrastructure.Persistence.Initialization;

/// <summary>
/// Ties every syncable connection that knows its system id, deleted ones included, to its
/// <see cref="ExternalSystem"/>, creating the systems it needs, and brings every system's link templates up to date
/// with the shapes Wayd knows. Runs on every boot and finds nothing once every connection is linked and every system
/// is current.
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
