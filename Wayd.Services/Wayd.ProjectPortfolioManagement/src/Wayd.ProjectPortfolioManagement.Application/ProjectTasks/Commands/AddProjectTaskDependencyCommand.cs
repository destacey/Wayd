namespace Wayd.ProjectPortfolioManagement.Application.ProjectTasks.Commands;

/// <summary>
/// Adds a dependency between two tasks (Finish-to-Start).
/// </summary>
public sealed record AddProjectTaskDependencyCommand(Guid ProjectId, Guid PredecessorId, Guid SuccessorId) : ICommand, IRequireLinkedEmployee;

public sealed class AddProjectTaskDependencyCommandValidator : CustomValidator<AddProjectTaskDependencyCommand>
{
    public AddProjectTaskDependencyCommandValidator()
    {
        RuleFor(x => x.ProjectId)
            .NotEmpty();

        RuleFor(x => x.PredecessorId)
            .NotEmpty();

        RuleFor(x => x.SuccessorId)
            .NotEmpty();

        RuleFor(x => x)
            .Must(x => x.PredecessorId != x.SuccessorId)
            .WithMessage("A task cannot depend on itself.");
    }
}

public sealed class AddProjectTaskDependencyCommandHandler(
    IProjectPortfolioManagementDbContext ppmDbContext,
    ICurrentPrincipal currentPrincipal,
    ICurrentUser currentUser,
    ILogger<AddProjectTaskDependencyCommandHandler> logger)
    : ICommandHandler<AddProjectTaskDependencyCommand>
{
    private readonly IProjectPortfolioManagementDbContext _ppmDbContext = ppmDbContext;
    private readonly ICurrentPrincipal _currentPrincipal = currentPrincipal;
    private readonly ICurrentUser _currentUser = currentUser;
    private readonly ILogger<AddProjectTaskDependencyCommandHandler> _logger = logger;

    public async Task<Result> Handle(AddProjectTaskDependencyCommand request, CancellationToken cancellationToken)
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

        var result = project.AddTaskDependency(actor, project.AncestryRoles(), request.PredecessorId, request.SuccessorId);
        if (result.IsFailure)
        {
            _logger.LogError("Failed to add dependency from {PredecessorId} to {SuccessorId}. Error: {Error}",
                request.PredecessorId, request.SuccessorId, result.Error);
            return result;
        }

        await _ppmDbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Successfully added dependency from {PredecessorId} to {SuccessorId}.",
            request.PredecessorId, request.SuccessorId);

        return Result.Success();
    }
}
