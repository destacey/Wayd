using Wayd.Common.Application.Requests.AppIntegration;

namespace Wayd.AppIntegration.Application.Connections.Queries;

/// <summary>
/// Finds the connections, not deleted, whose configuration has the workspace set up for one of their projects.
/// </summary>
public sealed class GetWorkspaceSyncHoldersQueryHandler(IAppIntegrationDbContext appIntegrationDbContext)
    : IQueryHandler<GetWorkspaceSyncHoldersQuery, IReadOnlyList<WorkspaceSyncHolderDto>>
{
    private readonly IAppIntegrationDbContext _appIntegrationDbContext = appIntegrationDbContext;

    public async Task<IReadOnlyList<WorkspaceSyncHolderDto>> Handle(GetWorkspaceSyncHoldersQuery request, CancellationToken cancellationToken)
    {
        // The configuration is encrypted, so the holders are found in memory; an organization has few connections.
        var connections = await _appIntegrationDbContext.AzureDevOpsBoardsConnections
            .AsNoTracking()
            .Where(c => !c.IsDeleted)
            .ToListAsync(cancellationToken);

        return [.. connections
            .Where(c => c.Configuration.Workspaces.Any(w => w.IntegrationState is not null && w.IntegrationState.InternalId == request.WorkspaceId))
            .OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(c => c.Id)
            .Select(c => new WorkspaceSyncHolderDto(c.Id, c.Name))];
    }
}
