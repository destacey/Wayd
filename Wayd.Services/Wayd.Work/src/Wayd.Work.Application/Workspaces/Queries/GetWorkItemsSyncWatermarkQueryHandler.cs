using Wayd.Common.Application.Requests.WorkManagement.Queries;
using Wayd.Common.Domain.Enums;
using Wayd.Work.Application.Persistence;

namespace Wayd.Work.Application.Workspaces.Queries;

/// <summary>
/// Reads the change time a workspace's differential item sync reads after.
/// </summary>
/// <remarks>
/// The newest item is only a fallback, for a workspace synced before the point was recorded: a sync that failed
/// part way can have saved an item newer than one it never reached, which a sync reading after it would then miss.
/// </remarks>
public sealed class GetWorkItemsSyncWatermarkQueryHandler(IWorkDbContext workDbContext) : IQueryHandler<GetWorkItemsSyncWatermarkQuery, Result<Instant?>>
{
    private readonly IWorkDbContext _workDbContext = workDbContext;

    /// <summary>Returns the recorded point, or else the newest change among the workspace's items.</summary>
    public async Task<Result<Instant?>> Handle(GetWorkItemsSyncWatermarkQuery request, CancellationToken cancellationToken)
    {
        var workspace = await _workDbContext.Workspaces
            .Where(w => w.Id == request.WorkspaceId && w.OwnershipInfo.Ownership == Ownership.Managed)
            .Select(w => new { w.WorkItemsSyncedThrough })
            .FirstOrDefaultAsync(cancellationToken);
        if (workspace is null)
            return Result.Failure<Instant?>($"Managed workspace {request.WorkspaceId} does not exist.");

        if (workspace.WorkItemsSyncedThrough is not null)
            return workspace.WorkItemsSyncedThrough;

        // Only items that came from the source: a workspace Wayd built and a sync then adopted holds items whose
        // change times are Wayd edits, and starting after one would pass over the source's older items.
        return await _workDbContext.WorkItems
            .Where(w => w.WorkspaceId == request.WorkspaceId && w.ExternalId != null)
            .Select(w => (Instant?)w.LastModified)
            .MaxAsync(cancellationToken);
    }
}
