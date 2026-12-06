using Wayd.Common.Application.Requests.WorkManagement.Commands;
using Wayd.Common.Domain.Models;
using Wayd.Work.Application.Persistence;

namespace Wayd.Work.Application.Workspaces.Commands;

/// <summary>Makes a workspace released to Wayd managed again by the project it came from, as the current user.</summary>
public sealed class AdoptExternalWorkspaceCommandHandler(
    IWorkDbContext workDbContext,
    ICurrentUser currentUser,
    IDateTimeProvider dateTimeProvider,
    ILogger<AdoptExternalWorkspaceCommandHandler> logger)
    : ICommandHandler<AdoptExternalWorkspaceCommand>
{
    private readonly IWorkDbContext _workDbContext = workDbContext;
    private readonly ICurrentUser _currentUser = currentUser;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;
    private readonly ILogger<AdoptExternalWorkspaceCommandHandler> _logger = logger;

    public async Task<Result> Handle(AdoptExternalWorkspaceCommand request, CancellationToken cancellationToken)
    {
        var workspace = await _workDbContext.Workspaces
            .FirstOrDefaultAsync(w => w.Id == request.WorkspaceId, cancellationToken);
        if (workspace is null)
            return Result.Failure("Workspace not found.");

        var result = workspace.Adopt(
            new ExternalReference(request.Connector, request.SystemId, request.ExternalId),
            EventActor.User(_currentUser.GetUserId(), _currentUser.GetEmployeeId()),
            _dateTimeProvider.Now);
        if (result.IsFailure)
        {
            _logger.LogWarning("Unable to adopt workspace {WorkspaceId}: {Error}", request.WorkspaceId, result.Error);
            return result;
        }

        await _workDbContext.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
