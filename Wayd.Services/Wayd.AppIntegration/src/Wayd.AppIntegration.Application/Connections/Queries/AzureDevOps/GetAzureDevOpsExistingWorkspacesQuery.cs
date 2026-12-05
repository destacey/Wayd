using Microsoft.EntityFrameworkCore;
using Wayd.AppIntegration.Application.Connections.Dtos.AzureDevOps;
using Wayd.Common.Application.Requests.WorkManagement.Queries;
using Wayd.Common.Domain.Enums.AppIntegrations;

namespace Wayd.AppIntegration.Application.Connections.Queries.AzureDevOps;

/// <summary>
/// The projects a connection lists but has not set up that already have a Wayd workspace, each with the connection
/// holding it. Empty while the connection does not know its organization's id.
/// </summary>
public sealed record GetAzureDevOpsExistingWorkspacesQuery(Guid ConnectionId) : IQuery<Result<List<AzureDevOpsExistingWorkspaceDto>>>;

public sealed class GetAzureDevOpsExistingWorkspacesQueryHandler(IAppIntegrationDbContext appIntegrationDbContext, IDispatcher dispatcher) : IQueryHandler<GetAzureDevOpsExistingWorkspacesQuery, Result<List<AzureDevOpsExistingWorkspaceDto>>>
{
    private readonly IAppIntegrationDbContext _appIntegrationDbContext = appIntegrationDbContext;
    private readonly IDispatcher _dispatcher = dispatcher;

    public async Task<Result<List<AzureDevOpsExistingWorkspaceDto>>> Handle(GetAzureDevOpsExistingWorkspacesQuery request, CancellationToken cancellationToken)
    {
        // Deleted connections are read too, so a workspace whose connection was deleted names it. The configuration
        // is encrypted, so holders are found in memory; an organization has few connections.
        var connections = await _appIntegrationDbContext.AzureDevOpsBoardsConnections
            .IgnoreQueryFilters()
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        var connection = connections.FirstOrDefault(c => c.Id == request.ConnectionId && !c.IsDeleted);
        if (connection is null)
            return Result.Failure<List<AzureDevOpsExistingWorkspaceDto>>($"Unable to find Azure DevOps connection with id {request.ConnectionId}.");

        if (string.IsNullOrWhiteSpace(connection.SystemId))
            return Result.Success<List<AzureDevOpsExistingWorkspaceDto>>([]);

        var notSetUp = connection.Configuration.Workspaces
            .Where(w => w.IntegrationState is null)
            .ToDictionary(w => w.ExternalId.ToString(), w => w.ExternalId, StringComparer.OrdinalIgnoreCase);
        if (notSetUp.Count == 0)
            return Result.Success<List<AzureDevOpsExistingWorkspaceDto>>([]);

        var workspaces = await _dispatcher.Send(new GetExternalWorkspacesQuery(Connector.AzureDevOps, connection.SystemId, [.. notSetUp.Keys]), cancellationToken);

        var existing = workspaces
            .Where(w => notSetUp.ContainsKey(w.ExternalId))
            .Select(w =>
            {
                // A live holder outranks a deleted one, since it is the one still syncing.
                var holder = connections
                    .Where(c => c.Id != connection.Id
                        && c.Configuration.Workspaces.Any(cw => cw.IntegrationState is not null && cw.IntegrationState.InternalId == w.Id))
                    .OrderBy(c => c.IsDeleted)
                    .ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
                    .FirstOrDefault();

                return new AzureDevOpsExistingWorkspaceDto
                {
                    WorkspaceExternalId = notSetUp[w.ExternalId],
                    WorkspaceId = w.Id,
                    WorkspaceKey = w.Key,
                    WorkspaceName = w.Name,
                    Ownership = w.Ownership,
                    HeldBy = holder is null ? null : new AzureDevOpsWorkspaceHolderDto(holder.Id, holder.Name, holder.IsDeleted),
                };
            })
            .OrderBy(w => w.WorkspaceKey, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return Result.Success(existing);
    }
}
