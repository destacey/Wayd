using Wayd.ProjectPortfolioManagement.Domain.Models;

namespace Wayd.ProjectPortfolioManagement.Application.ProjectTasks.Commands;

/// <summary>
/// Represents a command to update the placement of a task within a project, including its parent and/or order among
/// sibling tasks.
/// </summary>
/// <param name="ProjectId">The unique identifier of the project containing the task.</param>
/// <param name="TaskId">The unique identifier of the task to update.</param>
/// <param name="ParentId">The unique identifier of the parent stage or task. If it matches a stage, the task becomes a root task in that stage. If it matches a task, the task becomes a child of that task.</param>
/// <param name="Order">The one-based position to assign to the task among its siblings, or null to set the order last within the parent.</param>
public sealed record UpdateProjectTaskPlacementCommand(Guid ProjectId, Guid TaskId, Guid ParentId, int? Order) : ICommand, IRequireLinkedEmployee;

public sealed class UpdateProjectTaskPlacementCommandValidator : CustomValidator<UpdateProjectTaskPlacementCommand>
{
    public UpdateProjectTaskPlacementCommandValidator()
    {
        RuleFor(x => x.ProjectId)
            .NotEmpty();

        RuleFor(x => x.TaskId)
            .NotEmpty();

        RuleFor(x => x.ParentId)
            .NotEmpty()
            .WithMessage("ParentId is required and cannot be an empty GUID.");

        RuleFor(x => x.Order)
            .GreaterThan(0)
                .When(x => x.Order.HasValue)
                .WithMessage("Order must be greater than 0 when specified.");
    }
}

public sealed class UpdateProjectTaskPlacementCommandHandler(
    IProjectPortfolioManagementDbContext ppmDbContext,
    ICurrentPrincipal currentPrincipal,
    ICurrentUser currentUser,
    ILogger<UpdateProjectTaskPlacementCommandHandler> logger)
    : ICommandHandler<UpdateProjectTaskPlacementCommand>
{
    private readonly IProjectPortfolioManagementDbContext _ppmDbContext = ppmDbContext;
    private readonly ICurrentPrincipal _currentPrincipal = currentPrincipal;
    private readonly ICurrentUser _currentUser = currentUser;
    private readonly ILogger<UpdateProjectTaskPlacementCommandHandler> _logger = logger;

    public async Task<Result> Handle(UpdateProjectTaskPlacementCommand request, CancellationToken cancellationToken)
    {
        var actor = await _currentPrincipal.ResolvePpmActor(_currentUser, cancellationToken);

        var placement = await _ppmDbContext.ProjectTasks
            .Where(t => t.Id == request.TaskId)
            .Select(t => new { Parent = t.ParentId ?? t.ProjectStageId })
            .FirstOrDefaultAsync(cancellationToken);
        if (placement is null)
        {
            _logger.LogInformation("Project Task {TaskId} not found.", request.TaskId);
            return Result.Failure($"Project Task not found.");
        }

        // A move that would close a dependency loop is refused, which reads the whole plan with its dependencies,
        // so moves in one plan take turns, or two could each pass the check and together save a loop. A reorder
        // among the same siblings reads neither.
        var parentChanging = placement.Parent != request.ParentId;
        await using var unitOfWork = parentChanging ? await _ppmDbContext.BeginUnitOfWork(cancellationToken) : null;
        if (parentChanging)
            await _ppmDbContext.LockProjectPlan(request.ProjectId, cancellationToken);

        IQueryable<Project> query = _ppmDbContext.Projects
            .AsSplitQuery()
            .Include(p => p.Stages)
            .Include(p => p.Tasks);
        if (parentChanging)
            query = query.Include(p => p.Tasks).ThenInclude(t => t.Successors.Where(d => d.RemovedOn == null));

        var project = await query
            .Include(p => p.Roles)
            .Include(p => p.Portfolio).ThenInclude(p => p!.Roles)
            .Include(p => p.Program).ThenInclude(p => p!.Roles)
            .FirstOrDefaultAsync(p => p.Id == request.ProjectId, cancellationToken);
        if (project is null)
        {
            _logger.LogInformation("Project {ProjectId} not found.", request.ProjectId);
            return Result.Failure($"Project {request.ProjectId} not found.");
        }

        // The parent was read before the lock; a move that landed since would make this reorder a move without its
        // dependencies loaded, so with no loop check.
        var task = project.Tasks.FirstOrDefault(t => t.Id == request.TaskId);
        if (!parentChanging && task is not null && (task.ParentId ?? task.ProjectStageId) != request.ParentId)
        {
            _logger.LogInformation("Project task {TaskId} was moved while it was being reordered.", request.TaskId);
            return Result.Failure("This task was moved while you were reordering it. Reload the plan and try again.");
        }

        var changeResult = project.ChangeTaskPlacement(actor, project.AncestryRoles(), request.TaskId, request.ParentId, request.Order);
        if (changeResult.IsFailure)
        {
            _logger.LogError("Error changing placement for task {TaskId}. Error: {Error}", request.TaskId, changeResult.Error);
            return changeResult;
        }

        await _ppmDbContext.SaveChangesAsync(cancellationToken);
        if (unitOfWork is not null)
            await unitOfWork.CommitAsync(cancellationToken);

        _logger.LogInformation("Successfully changed placement for task {TaskId} and parent {ParentId}.", request.TaskId, request.ParentId);

        return Result.Success();
    }
}
