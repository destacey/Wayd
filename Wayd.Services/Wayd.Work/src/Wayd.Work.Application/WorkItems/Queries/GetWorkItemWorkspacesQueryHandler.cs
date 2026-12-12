using Wayd.Common.Application.Requests.WorkManagement.Queries;
using Wayd.Common.Domain.Enums;
using Wayd.Work.Application.Persistence;

namespace Wayd.Work.Application.WorkItems.Queries;

/// <summary>
/// Finds which workspace holds each work item of an external system, so a revision read outside its
/// item's workspace can be filed with the item.
/// </summary>
/// <remarks>
/// Only managed workspaces hold items for a sync: a released workspace keeps its system id and its items'
/// external ids, but the history sync refuses it, and filing revisions there would fail every page that
/// held one of them.
/// </remarks>
public sealed class GetWorkItemWorkspacesQueryHandler(IWorkDbContext workDbContext) : IQueryHandler<GetWorkItemWorkspacesQuery, Result<IReadOnlyDictionary<int, Guid>>>
{
    // Keeps IN lists inside SQL Server's parameter limit.
    private const int LookupBatchSize = 1000;

    private readonly IWorkDbContext _workDbContext = workDbContext;

    /// <summary>Looks the items up in batches, among the given workspaces that are still managed.</summary>
    public async Task<Result<IReadOnlyDictionary<int, Guid>>> Handle(GetWorkItemWorkspacesQuery request, CancellationToken cancellationToken)
    {
        var workspaces = new Dictionary<int, Guid>();
        if (request.WorkspaceIds.Count == 0)
            return workspaces;

        var workspaceIds = request.WorkspaceIds.Distinct().ToArray();
        foreach (var batch in request.ExternalWorkItemIds.Distinct().Chunk(LookupBatchSize))
        {
            var rows = await _workDbContext.WorkItems
                .Where(w => workspaceIds.Contains(w.WorkspaceId)
                    && w.Workspace.OwnershipInfo.Ownership == Ownership.Managed
                    && w.ExternalId != null
                    && batch.Contains(w.ExternalId.Value))
                .Select(w => new { ExternalId = w.ExternalId!.Value, w.WorkspaceId })
                .ToListAsync(cancellationToken);

            foreach (var row in rows)
                workspaces[row.ExternalId] = row.WorkspaceId;
        }

        return workspaces;
    }
}
