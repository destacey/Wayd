using Wayd.Common.Application.Requests.WorkManagement.Commands;
using Wayd.Common.Domain.Enums;
using Wayd.Work.Application.Persistence;

namespace Wayd.Work.Application.Workspaces.Commands;

/// <summary>
/// Moves the point a managed workspace's differential item sync reads after, once an item sync has completed
/// every step.
/// </summary>
public sealed class RecordWorkItemsSyncedCommandHandler(IWorkDbContext workDbContext) : ICommandHandler<RecordWorkItemsSyncedCommand>
{
    private readonly IWorkDbContext _workDbContext = workDbContext;

    /// <summary>Records the point, saving only when it moves.</summary>
    public async Task<Result> Handle(RecordWorkItemsSyncedCommand request, CancellationToken cancellationToken)
    {
        var workspace = await _workDbContext.Workspaces
            .FirstOrDefaultAsync(w => w.Id == request.WorkspaceId && w.OwnershipInfo.Ownership == Ownership.Managed, cancellationToken);
        if (workspace is null)
            return Result.Failure($"Managed workspace {request.WorkspaceId} does not exist.");

        if (workspace.WorkItemsSynced(request.SyncedThrough))
            await _workDbContext.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
