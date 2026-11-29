namespace Wayd.ProjectPortfolioManagement.Application.ProjectTasks.Commands;

/// <summary>
/// Removes (soft deletes) a dependency between two tasks.
/// </summary>
public sealed record RemoveProjectTaskDependencyCommand(Guid ProjectId, Guid PredecessorId, Guid SuccessorId) : ICommand, IRequireLinkedEmployee;

public sealed class RemoveProjectTaskDependencyCommandValidator : CustomValidator<RemoveProjectTaskDependencyCommand>
{
    public RemoveProjectTaskDependencyCommandValidator()
    {
        RuleFor(x => x.PredecessorId)
            .NotEmpty();

        RuleFor(x => x.SuccessorId)
            .NotEmpty();
    }
}

public sealed class RemoveProjectTaskDependencyCommandHandler(
    IProjectPortfolioManagementDbContext ppmDbContext,
    ICurrentPrincipal currentPrincipal,
    ICurrentUser currentUser,
    IDateTimeProvider dateTimeProvider,
    ILogger<RemoveProjectTaskDependencyCommandHandler> logger)
    : ICommandHandler<RemoveProjectTaskDependencyCommand>
{
    private readonly IProjectPortfolioManagementDbContext _ppmDbContext = ppmDbContext;
    private readonly ICurrentPrincipal _currentPrincipal = currentPrincipal;
    private readonly ICurrentUser _currentUser = currentUser;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;
    private readonly ILogger<RemoveProjectTaskDependencyCommandHandler> _logger = logger;

    public async Task<Result> Handle(RemoveProjectTaskDependencyCommand request, CancellationToken cancellationToken)
    {
        var actor = await _currentPrincipal.ResolvePpmActor(_currentUser, cancellationToken);

        // Only the two tasks, and the predecessor's dependencies: the domain reads no others.
        var project = await _ppmDbContext.Projects
            .AsSplitQuery()
            .Include(p => p.Tasks.Where(t => t.Id == request.PredecessorId || t.Id == request.SuccessorId))
            .ThenInclude(t => t.Successors)
            .Include(p => p.Roles)
            .Include(p => p.Portfolio).ThenInclude(p => p!.Roles)
            .Include(p => p.Program).ThenInclude(p => p!.Roles)
            .FirstOrDefaultAsync(p => p.Id == request.ProjectId, cancellationToken);
        if (project is null)
        {
            _logger.LogInformation("Project {ProjectId} not found.", request.ProjectId);
            return Result.Failure("Project not found.");
        }

        var result = project.RemoveTaskDependency(actor, project.AncestryRoles(), request.PredecessorId, request.SuccessorId, _dateTimeProvider.Now);
        if (result.IsFailure)
        {
            _logger.LogError("Failed to remove dependency from {PredecessorId} to {SuccessorId}. Error: {Error}",
                request.PredecessorId, request.SuccessorId, result.Error);
            return result;
        }

        await _ppmDbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Successfully removed dependency from {PredecessorId} to successor {SuccessorId}.",
            request.PredecessorId, request.SuccessorId);

        return Result.Success();
    }
}
