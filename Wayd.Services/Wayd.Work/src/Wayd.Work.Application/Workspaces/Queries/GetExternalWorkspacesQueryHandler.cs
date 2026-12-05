using Wayd.Common.Application.Requests.WorkManagement.Queries;
using Wayd.Work.Application.Persistence;

namespace Wayd.Work.Application.Workspaces.Queries;

public sealed class GetExternalWorkspacesQueryHandler(IWorkDbContext workDbContext) : IQueryHandler<GetExternalWorkspacesQuery, IReadOnlyList<ExternalWorkspaceDto>>
{
    private readonly IWorkDbContext _workDbContext = workDbContext;

    public async Task<IReadOnlyList<ExternalWorkspaceDto>> Handle(GetExternalWorkspacesQuery request, CancellationToken cancellationToken)
    {
        if (request.ExternalIds.Count == 0)
            return [];

        var externalIds = request.ExternalIds.ToList();
        var systemId = request.SystemId.Trim();

        return await _workDbContext.Workspaces
            .Where(w => w.OwnershipInfo.Connector == request.Connector
                && w.OwnershipInfo.ExternalId != null
                && externalIds.Contains(w.OwnershipInfo.ExternalId)
                && (w.OwnershipInfo.SystemId == null || w.OwnershipInfo.SystemId == systemId))
            .OrderBy(w => w.Key)
            .Select(w => new ExternalWorkspaceDto(
                w.Id,
                w.Key.Value,
                w.Name,
                w.OwnershipInfo.ExternalId!,
                w.OwnershipInfo.SystemId,
                w.OwnershipInfo.Ownership,
                w.WorkProcessId,
                w.IsActive))
            .ToListAsync(cancellationToken);
    }
}
