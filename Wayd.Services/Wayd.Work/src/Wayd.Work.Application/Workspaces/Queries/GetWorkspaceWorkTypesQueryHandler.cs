using Wayd.Common.Application.Persistence;
using Wayd.Common.Application.Requests.WorkManagement.Interfaces;
using Wayd.Common.Application.Requests.WorkManagement.Queries;
using Wayd.Work.Application.Persistence;
using Wayd.Work.Application.WorkProcesses;
using Wayd.Work.Application.WorkTypes.Dtos;

namespace Wayd.Work.Application.Workspaces.Queries;

/// <summary>
/// Reads the work types of a workspace's work process: those with an entry in the process's managed scheme in the
/// status workflow engine.
/// </summary>
/// <remarks>
/// A source sync asks the outside system for items of these types only, so this must stay the set
/// <see cref="WorkItems.Commands.SyncExternalWorkItemsCommandHandler"/> accepts: a type it accepts but this leaves out
/// is never fetched again, so its items go stale, and one this adds is fetched only to be skipped.
/// </remarks>
public sealed class GetWorkspaceWorkTypesQueryHandler(
    IWorkDbContext workDbContext,
    IStatusWorkflowDbContext statusWorkflowDbContext,
    ILogger<GetWorkspaceWorkTypesQueryHandler> logger)
    : IQueryHandler<GetWorkspaceWorkTypesQuery, Result<IReadOnlyList<IWorkTypeDto>>>
{
    private readonly IWorkDbContext _workDbContext = workDbContext;
    private readonly IStatusWorkflowDbContext _statusWorkflowDbContext = statusWorkflowDbContext;
    private readonly ILogger<GetWorkspaceWorkTypesQueryHandler> _logger = logger;

    /// <summary>
    /// The workspace's work types; empty when its process is one Wayd owns or is not yet in the engine, and a
    /// failure when no workspace has the id or key.
    /// </summary>
    public async Task<Result<IReadOnlyList<IWorkTypeDto>>> Handle(GetWorkspaceWorkTypesQuery request, CancellationToken cancellationToken)
    {
        var workspaces = _workDbContext.Workspaces.AsQueryable();
        workspaces = request.Id is Guid id
            ? workspaces.Where(w => w.Id == id)
            : workspaces.Where(w => w.Key == request.Key);

        var workspace = await workspaces
            .Select(w => new { w.WorkProcessId })
            .FirstOrDefaultAsync(cancellationToken);
        if (workspace is null)
        {
            _logger.LogWarning("Unable to read the work types of workspace {WorkspaceIdOrKey} because it does not exist.", request.Id?.ToString() ?? request.Key?.Value);
            return Result.Failure<IReadOnlyList<IWorkTypeDto>>($"Workspace {request.Id?.ToString() ?? request.Key?.Value} not found.");
        }

        var process = await _workDbContext.WorkProcesses
            .Where(p => p.Id == workspace.WorkProcessId)
            .Select(p => new { p.OwnershipInfo.ExternalId })
            .FirstOrDefaultAsync(cancellationToken);
        Guid? processExternalId = Guid.TryParse(process?.ExternalId, out var externalId) ? externalId : null;

        var recordTypeIds = await _statusWorkflowDbContext.SchemeRecordTypeIds(processExternalId, cancellationToken);
        if (recordTypeIds.Count == 0)
            return Result.Success<IReadOnlyList<IWorkTypeDto>>([]);

        var workTypes = await _workDbContext.WorkTypes
            .LinkedTo(recordTypeIds)
            .ProjectToType<WorkTypeDto>()
            .ToListAsync(cancellationToken);

        return workTypes;
    }
}
