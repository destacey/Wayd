using Wayd.Common.Application.Requests.WorkManagement.Commands;
using Wayd.Work.Application.Persistence;

namespace Wayd.Work.Application.WorkItems.Commands;

/// <summary>
/// Applies an admin's identity decision to work already synced.
/// </summary>
/// <remarks>
/// Applies the mapping as it stands when this runs, not as it stood when the repoint was queued, so a run that is
/// late, out of order or retried after a newer decision writes the newer one, and running it again changes nothing.
/// What it writes, and why set-based, is <see cref="ExternalIdentityAttribution"/>.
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

        // Every system's mappings of the identity, not one's: work items record only the external id, so all of them
        // reach the same rows.
        var connector = request.Connector;
        var current = await ExternalIdentityAttribution.CurrentEmployees(
            _workDbContext, m => m.Connector == connector, [externalId], cancellationToken);

        if (!current.TryGetValue(externalId, out var employeeId))
        {
            _logger.LogInformation(
                "Skipped repointing work item attribution: no mapping of {Connector} identity {ExternalId}.",
                request.Connector, externalId);
            return Result.Success();
        }

        var counts = await ExternalIdentityAttribution.Repoint(_workDbContext, externalId, employeeId, cancellationToken);

        if (counts.Total > 0)
        {
            _logger.LogInformation(
                "Repointed {Connector} identity {ExternalId} to employee {EmployeeId}: {AssignedCount} assigned, {CreatedCount} created, {LastModifiedCount} last-modified, {HistoryCount} history periods.",
                request.Connector, externalId, employeeId, counts.Assigned, counts.Created, counts.LastModified, counts.History);
        }

        return Result.Success();
    }
}
