using Wayd.Common.Application.Requests.WorkManagement.Commands;
using Wayd.Common.Domain.AppIntegrations;
using Wayd.Work.Application.Persistence;

namespace Wayd.Work.Application.WorkItems.Commands;

/// <summary>
/// Applies an admin's identity decision to work already synced.
/// </summary>
/// <remarks>
/// Applies the mapping as it stands when this runs, not as it stood when the repoint was queued, so a run that is
/// late, out of order or retried after a newer decision writes the newer one, and running it again changes nothing.
/// <para>
/// Repairs all three attributions the sync resolves — assignee, author, and last-modifier — and
/// the assignee in the work item history, so a mapping fixes the whole record rather than the half
/// a user happens to look at first.
/// </para>
/// <para>
/// Set-based rather than loading aggregates: a single identity can own tens of thousands of work
/// items, and every column written here is a denormalized attribution pointer that carries no
/// domain invariant of its own — the invariant lives on the mapping row this is driven from.
/// </para>
/// <para>
/// Only items whose sync recorded an external identity id can be reached. Items synced before
/// those columns existed have no pointer, so a full sync has to run before a mapping can repoint
/// them.
/// </para>
/// </remarks>
public sealed class RepointWorkItemAttributionCommandHandler(
    IWorkDbContext workDbContext,
    ILogger<RepointWorkItemAttributionCommandHandler> logger)
    : ICommandHandler<RepointWorkItemAttributionCommand>
{
    private readonly IWorkDbContext _workDbContext = workDbContext;
    private readonly ILogger<RepointWorkItemAttributionCommandHandler> _logger = logger;

    public async Task<Result> Handle(RepointWorkItemAttributionCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.ExternalId))
            return Result.Failure("An external identity id is required to repoint work item attribution.");

        var externalId = request.ExternalId.Trim();

        // Every mapping of the identity, not one: until a sync merges them, each connection to a system can hold its
        // own, and all of them point at the same work items. The database compares external ids without regard to case.
        var mappings = await _workDbContext.ExternalIdentityMappings
            .AsNoTracking()
            .Where(m => m.Connector == request.Connector && m.ExternalId == externalId)
            .ToListAsync(cancellationToken);

        if (mappings.Count == 0)
        {
            _logger.LogInformation(
                "Skipped repointing work item attribution: no mapping of {Connector} identity {ExternalId}.",
                request.Connector, externalId);
            return Result.Success();
        }

        // The mapping a merge would keep, so duplicates that disagree resolve the way the sync resolves them.
        var employeeId = ExternalIdentityMappingKeying.Kept(mappings).Single().EmployeeId;

        // All three attributions the sync resolves, so a mapping repairs the record rather
        // than half of it. Each is its own set-based statement: they match different rows
        // (one person may have created an item someone else is assigned), and each column
        // has its own index to seek on.
        var assignedUpdated = await _workDbContext.WorkItems
            .Where(wi => wi.ExtendedProps != null
                && wi.ExtendedProps.AssignedToExternalId == externalId
                && wi.AssignedToId != employeeId)
            .ExecuteUpdateAsync(
                s => s.SetProperty(wi => wi.AssignedToId, employeeId),
                cancellationToken);

        var createdUpdated = await _workDbContext.WorkItems
            .Where(wi => wi.ExtendedProps != null
                && wi.ExtendedProps.CreatedByExternalId == externalId
                && wi.CreatedById != employeeId)
            .ExecuteUpdateAsync(
                s => s.SetProperty(wi => wi.CreatedById, employeeId),
                cancellationToken);

        var lastModifiedUpdated = await _workDbContext.WorkItems
            .Where(wi => wi.ExtendedProps != null
                && wi.ExtendedProps.LastModifiedByExternalId == externalId
                && wi.LastModifiedById != employeeId)
            .ExecuteUpdateAsync(
                s => s.SetProperty(wi => wi.LastModifiedById, employeeId),
                cancellationToken);

        // History periods resolve the assignee the same way, so a mapping corrects the past too.
        var historyUpdated = await _workDbContext.WorkItemStateHistory
            .Where(h => h.AssignedToExternalId == externalId
                && h.AssignedToId != employeeId)
            .ExecuteUpdateAsync(
                s => s.SetProperty(h => h.AssignedToId, employeeId),
                cancellationToken);

        if (assignedUpdated + createdUpdated + lastModifiedUpdated + historyUpdated > 0)
        {
            _logger.LogInformation(
                "Repointed {Connector} identity {ExternalId} to employee {EmployeeId}: {AssignedCount} assigned, {CreatedCount} created, {LastModifiedCount} last-modified, {HistoryCount} history periods.",
                request.Connector, externalId, employeeId, assignedUpdated, createdUpdated, lastModifiedUpdated, historyUpdated);
        }

        return Result.Success();
    }
}
