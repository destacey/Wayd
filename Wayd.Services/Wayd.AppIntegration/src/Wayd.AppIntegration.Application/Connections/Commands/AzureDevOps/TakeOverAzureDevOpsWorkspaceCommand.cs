using Microsoft.EntityFrameworkCore;

namespace Wayd.AppIntegration.Application.Connections.Commands.AzureDevOps;

/// <summary>
/// Has a connection take over the Wayd workspace already integrated for one of its projects, taking it from every
/// other connection that holds it, in one save.
/// </summary>
/// <param name="WorkspaceExternalId">The project, as the connection lists it.</param>
/// <param name="WorkspaceId">The Wayd workspace integrated for the project.</param>
/// <param name="WorkspaceKey">The Wayd workspace's key, which the Activity entry names.</param>
public sealed record TakeOverAzureDevOpsWorkspaceCommand(Guid ConnectionId, Guid WorkspaceExternalId, Guid WorkspaceId, string WorkspaceKey) : ICommand;

public sealed class TakeOverAzureDevOpsWorkspaceCommandHandler(IAppIntegrationDbContext appIntegrationDbContext, ICurrentUser currentUser, IDateTimeProvider dateTimeProvider, ILogger<TakeOverAzureDevOpsWorkspaceCommandHandler> logger) : ICommandHandler<TakeOverAzureDevOpsWorkspaceCommand>
{
    /// <summary>Why a take over that raced another change to one of the connections was refused.</summary>
    public const string ConcurrentChangeError = "A connection holding this project changed while it was being taken over. Refresh the projects and try again.";

    private readonly IAppIntegrationDbContext _appIntegrationDbContext = appIntegrationDbContext;
    private readonly ICurrentUser _currentUser = currentUser;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;
    private readonly ILogger<TakeOverAzureDevOpsWorkspaceCommandHandler> _logger = logger;

    public async Task<Result> Handle(TakeOverAzureDevOpsWorkspaceCommand request, CancellationToken cancellationToken)
    {
        // A deleted connection's record still names the workspaces it held. It never syncs again, but it gives the
        // workspace up too, so no record names two holders and its Activity shows where its workspaces went.
        var connections = await _appIntegrationDbContext.AzureDevOpsBoardsConnections
            .IgnoreQueryFilters()
            .ToListAsync(cancellationToken);

        var connection = connections.FirstOrDefault(c => c.Id == request.ConnectionId && !c.IsDeleted);
        if (connection is null)
        {
            _logger.LogError("Unable to find Azure DevOps connection with id {ConnectionId}.", request.ConnectionId);
            return Result.Failure($"Unable to find Azure DevOps connection with id {request.ConnectionId}.");
        }

        // The configuration is encrypted, so the holders are found in memory; an organization has few connections.
        var holders = connections
            .Where(c => c.Id != connection.Id
                && c.Configuration.Workspaces.Any(w => w.IntegrationState is not null && w.IntegrationState.InternalId == request.WorkspaceId))
            .ToList();

        var result = connection.TakeOverWorkspace(
            request.WorkspaceExternalId,
            request.WorkspaceId,
            request.WorkspaceKey,
            holders,
            EventActor.User(_currentUser.GetUserId(), _currentUser.GetEmployeeId()),
            _dateTimeProvider.Now);
        if (result.IsFailure)
        {
            _logger.LogWarning("Connection {ConnectionId} could not take over workspace {WorkspaceId}: {Error}", request.ConnectionId, request.WorkspaceId, result.Error);
            return result;
        }

        // A holder's sync saving its configuration between this read and this save would hand the workspace back
        // to it, leaving two holders; the connection's row version refuses the later of the two writes instead.
        try
        {
            await _appIntegrationDbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            _logger.LogWarning("Connection {ConnectionId} could not take over workspace {WorkspaceId}: a connection changed concurrently.", request.ConnectionId, request.WorkspaceId);
            return Result.Failure(ConcurrentChangeError);
        }

        _logger.LogInformation("Connection {ConnectionId} took over workspace {WorkspaceId} from {PreviousConnectionCount} connection(s).", request.ConnectionId, request.WorkspaceId, holders.Count);

        return Result.Success();
    }
}
