using Wayd.Common.Application.Requests.AppIntegration;
using Wayd.Common.Domain.Enums;
using Wayd.Common.Domain.Events.AppIntegration;
using Wayd.Work.Application.Persistence;

namespace Wayd.Work.Application.WorkExternalSystems.EventHandlers;

/// <summary>
/// Keeps the Work module's <c>WorkExternalSystem</c> copy of each outside system (same Id).
/// </summary>
/// <remarks>
/// The <c>ExternalSystem*</c> events are delivered durably (see <c>DurableEventRoutes</c>): at least once and in no
/// guaranteed order. This handler follows the rules in "Consuming an event" (docs/contributing/domain-events.mdx): a
/// change older than the one the copy already holds is skipped, and a missing copy is created from the system's
/// current state. A copy missing for a moment only leaves records without a link until it arrives.
/// </remarks>
public sealed class ExternalSystemSyncHandler(IWorkDbContext workDbContext, IDispatcher dispatcher, ILogger<ExternalSystemSyncHandler> logger)
{
    private readonly IWorkDbContext _workDbContext = workDbContext;
    private readonly IDispatcher _dispatcher = dispatcher;
    private readonly ILogger<ExternalSystemSyncHandler> _logger = logger;

    public async Task Handle(ExternalSystemCreatedEvent @event, CancellationToken cancellationToken)
    {
        if (await _workDbContext.WorkExternalSystems.AnyAsync(x => x.Id == @event.Id, cancellationToken))
        {
            _logger.LogInformation("Work {SystemActionType} for a new ExternalSystem skipped: ExternalSystem {ExternalSystemId} already has a copy.", SystemActionType.ServiceDataReplication, @event.Id);
            return;
        }

        await CreateFromSource(@event.Id, @event.Timestamp, cancellationToken);
    }

    public async Task Handle(ExternalSystemDetailsUpdatedEvent @event, CancellationToken cancellationToken)
    {
        var existing = await _workDbContext.WorkExternalSystems
            .FirstOrDefaultAsync(x => x.Id == @event.Id, cancellationToken);
        if (existing is null)
        {
            await CreateFromSource(@event.Id, @event.Timestamp, cancellationToken);
            return;
        }

        // An event raised before systems held templates carries none; the source's current templates stand in.
        var linkTemplates = @event.LinkTemplates;
        if (linkTemplates is null)
        {
            var source = await _dispatcher.Send(new GetSimpleExternalSystemQuery(@event.Id), cancellationToken);
            linkTemplates = source?.LinkTemplates ?? existing.LinkTemplates;
        }

        if (!existing.ApplyDetails(@event.Name, linkTemplates, @event.Timestamp))
        {
            _logger.LogInformation("Work {SystemActionType} for an ExternalSystem details change skipped: ExternalSystem {ExternalSystemId} already holds this or a newer change.", SystemActionType.ServiceDataReplication, @event.Id);
            return;
        }

        await _workDbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Successful Work {SystemActionType} for the ExternalSystem {ExternalSystemId} details change.", SystemActionType.ServiceDataReplication, @event.Id);
    }

    private async Task CreateFromSource(Guid systemId, Instant timestamp, CancellationToken cancellationToken)
    {
        var source = await _dispatcher.Send(new GetSimpleExternalSystemQuery(systemId), cancellationToken);
        if (source is null)
        {
            _logger.LogInformation("Work {SystemActionType} copy not created: ExternalSystem {ExternalSystemId} no longer exists.", SystemActionType.ServiceDataReplication, systemId);
            return;
        }

        await _workDbContext.WorkExternalSystems.AddAsync(new WorkExternalSystem(source, timestamp), cancellationToken);
        await _workDbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Successful Work {SystemActionType} creating ExternalSystem {ExternalSystemId} from its source.", SystemActionType.ServiceDataReplication, systemId);
    }
}
