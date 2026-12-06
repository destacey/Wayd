using Wayd.Common.Application.Requests.AppIntegration;
using Wayd.Common.Domain.Enums;
using Wayd.Work.Application.Iterations;
using Wayd.Work.Application.Persistence;

namespace Wayd.Work.Application.Workspaces.Commands;

/// <summary>
/// Releases a managed workspace to Wayd, together with the managed iterations of its project: the sync reads them
/// per project, so an iteration left managed would be synced by nothing, and one released alone would be adopted
/// straight back. Refused while any connection still syncs the workspace.
/// </summary>
/// <param name="Id">The workspace to release.</param>
public sealed record ReleaseWorkspaceCommand(Guid Id) : ICommand;

/// <summary>Requires the workspace to release.</summary>
public sealed class ReleaseWorkspaceCommandValidator : AbstractValidator<ReleaseWorkspaceCommand>
{
    public ReleaseWorkspaceCommandValidator()
    {
        RuleFor(c => c.Id)
            .NotEmpty();
    }
}

/// <summary>Releases a workspace no connection syncs, with its project's iterations, as the current user.</summary>
public sealed class ReleaseWorkspaceCommandHandler(
    IWorkDbContext workDbContext,
    IDispatcher dispatcher,
    ICurrentUser currentUser,
    IDateTimeProvider dateTimeProvider,
    ILogger<ReleaseWorkspaceCommandHandler> logger)
    : ICommandHandler<ReleaseWorkspaceCommand>
{
    private readonly IWorkDbContext _workDbContext = workDbContext;
    private readonly IDispatcher _dispatcher = dispatcher;
    private readonly ICurrentUser _currentUser = currentUser;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;
    private readonly ILogger<ReleaseWorkspaceCommandHandler> _logger = logger;

    public async Task<Result> Handle(ReleaseWorkspaceCommand request, CancellationToken cancellationToken)
    {
        var workspace = await _workDbContext.Workspaces
            .FirstOrDefaultAsync(w => w.Id == request.Id, cancellationToken);
        if (workspace is null)
            return Result.Failure("Workspace not found.");

        if (workspace.OwnershipInfo.Ownership is not Ownership.Managed)
            return Result.Failure($"Workspace {workspace.Key} is not synced from an outside system, so there is nothing to release.");

        var holders = await _dispatcher.Send(new GetWorkspaceSyncHoldersQuery(workspace.Id), cancellationToken);
        if (holders.Count > 0)
        {
            _logger.LogWarning("Unable to release workspace {WorkspaceId}: connection(s) {ConnectionIds} still sync it.", workspace.Id, holders.Select(h => h.Id));
            return Result.Failure($"Workspace {workspace.Key} is still synced by {string.Join(", ", holders.Select(h => h.Name))}. Delete that connection before releasing the workspace.");
        }

        var reference = workspace.OwnershipInfo.GetExternalReference()!;
        var iterations = await _workDbContext.Iterations
            .Where(i => i.OwnershipInfo.Ownership == Ownership.Managed
                && i.OwnershipInfo.Connector == reference.Connector
                && (reference.SystemId == null || i.OwnershipInfo.SystemId == reference.SystemId)
                && i.ExternalMetadata.Any(m => m.Name == IterationMetadataNames.ProjectId && m.Value == reference.ExternalId))
            .ToListAsync(cancellationToken);

        var actor = EventActor.User(_currentUser.GetUserId(), _currentUser.GetEmployeeId());
        var now = _dateTimeProvider.Now;

        var result = workspace.Release(actor, now);
        if (result.IsFailure)
            return result;

        foreach (var iteration in iterations)
        {
            var iterationResult = iteration.Release(actor, now);
            if (iterationResult.IsFailure)
                return iterationResult;
        }

        await _workDbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Released workspace {WorkspaceId} and {IterationCount} iteration(s) to Wayd.", workspace.Id, iterations.Count);

        return Result.Success();
    }
}
