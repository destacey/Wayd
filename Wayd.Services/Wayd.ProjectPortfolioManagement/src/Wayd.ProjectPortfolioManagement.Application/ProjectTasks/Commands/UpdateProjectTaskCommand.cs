using Wayd.ProjectPortfolioManagement.Application.Common;
using Wayd.ProjectPortfolioManagement.Domain.Enums;
using Wayd.ProjectPortfolioManagement.Domain.Models;

namespace Wayd.ProjectPortfolioManagement.Application.ProjectTasks.Commands;

public sealed record UpdateProjectTaskCommand(
    Guid Id,
    string Name,
    string? Description,
    Domain.Enums.TaskStatus Status,
    TaskPriority Priority,
    Progress? Progress,
    Guid ParentId,
    FlexibleDateRange? PlannedDateRange,
    LocalDate? PlannedDate,
    decimal? EstimatedEffortHours,
    List<Guid>? AssigneeIds,
    List<Guid>? DeliverableIds = null
) : ICommand, IRequireLinkedEmployee;

public sealed class UpdateProjectTaskCommandValidator : AbstractValidator<UpdateProjectTaskCommand>
{
    public UpdateProjectTaskCommandValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty();

        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(128);

        RuleFor(x => x.Description)
            .MaximumLength(2048);

        RuleFor(x => x.Status)
            .IsInEnum();

        RuleFor(x => x.Priority)
            .IsInEnum();

        RuleFor(x => x.ParentId)
            .NotEmpty()
            .WithMessage("ParentId is required and cannot be an empty GUID.");

        RuleFor(x => x.EstimatedEffortHours)
            .GreaterThan(0)
            .When(x => x.EstimatedEffortHours.HasValue);

        RuleFor(x => x.AssigneeIds)
            .Must(ids => ids == null || ids.All(id => id != Guid.Empty))
            .WithMessage("AssigneeIds cannot contain empty GUIDs.");

        RuleFor(x => x.DeliverableIds)
            .Must(ids => ids == null || ids.All(id => id != Guid.Empty))
            .WithMessage("DeliverableIds cannot contain empty GUIDs.");
    }
}

public sealed class UpdateProjectTaskCommandHandler(
    IProjectPortfolioManagementDbContext ppmDbContext,
    ICurrentPrincipal currentPrincipal,
    ICurrentUser currentUser,
    ILogger<UpdateProjectTaskCommandHandler> logger,
    IDateTimeProvider dateTimeProvider)
    : ICommandHandler<UpdateProjectTaskCommand>
{
    private readonly IProjectPortfolioManagementDbContext _ppmDbContext = ppmDbContext;
    private readonly ICurrentPrincipal _currentPrincipal = currentPrincipal;
    private readonly ICurrentUser _currentUser = currentUser;
    private readonly ILogger<UpdateProjectTaskCommandHandler> _logger = logger;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;

    public async Task<Result> Handle(UpdateProjectTaskCommand request, CancellationToken cancellationToken)
    {
        var deliverableIds = request.DeliverableIds?.Distinct().ToList() ?? [];
        var actor = await _currentPrincipal.ResolvePpmActor(_currentUser, cancellationToken);

        var placement = await _ppmDbContext.ProjectTasks
            .Where(t => t.Id == request.Id)
            .Select(t => new { t.ProjectId, Parent = t.ParentId ?? t.ProjectStageId })
            .FirstOrDefaultAsync(cancellationToken);
        if (placement is null)
        {
            _logger.LogInformation("Project task {TaskId} not found.", request.Id);
            return Result.Failure("Project task not found.");
        }

        // A parent change that would close a dependency loop is refused, which reads the whole plan with its
        // dependencies, so such changes to one plan take turns, or two could each pass the check and together save a
        // loop. Any other edit reads neither.
        var parentChanging = placement.Parent != request.ParentId;
        await using var unitOfWork = parentChanging ? await _ppmDbContext.BeginUnitOfWork(cancellationToken) : null;
        if (parentChanging)
            await _ppmDbContext.LockProjectPlan(placement.ProjectId, cancellationToken);

        // Only this task's deliverable links and the named deliverables: setting links reads no others.
        IQueryable<Project> query = _ppmDbContext.Projects
            .AsSplitQuery()
            .Include(p => p.Stages)
            .Include(p => p.Tasks)
            .ThenInclude(t => t.Roles)
            .Include(p => p.Tasks)
            .ThenInclude(t => t.DeliverableLinks.Where(l => l.ProjectTaskId == request.Id));
        if (parentChanging)
            query = query.Include(p => p.Tasks).ThenInclude(t => t.Successors.Where(d => d.RemovedOn == null));

        var project = await query
            .Include(p => p.Deliverables.Where(d => deliverableIds.Contains(d.Id)))
            .Include(p => p.Roles)
            .Include(p => p.Portfolio).ThenInclude(p => p!.Roles)
            .Include(p => p.Program).ThenInclude(p => p!.Roles)
            .FirstOrDefaultAsync(p => p.Tasks.Any(t => t.Id == request.Id), cancellationToken);
        if (project is null)
        {
            _logger.LogInformation("Project task {TaskId} not found.", request.Id);
            return Result.Failure("Project task not found.");
        }

        var task = project.Tasks.First(t => t.Id == request.Id);

        // The parent was read before the lock; a move that landed since would make this edit move the task back
        // without its dependencies loaded, so with no loop check.
        if (!parentChanging && (task.ParentId ?? task.ProjectStageId) != request.ParentId)
        {
            _logger.LogInformation("Project task {TaskId} was moved while it was being updated.", request.Id);
            return Result.Failure("This task was moved while you were editing it. Reload it and try again.");
        }

        // Validate parent — ParentId can be a stage or task, domain handles full validation
        if (request.ParentId == request.Id)
        {
            _logger.LogInformation("Cannot set task {TaskId} as its own parent.", request.Id);
            return Result.Failure("A task cannot be its own parent.");
        }

        var roles = GetRoles(request);
        var peopleExist = await _ppmDbContext.EnsureEmployeesExist(roles?.Values.SelectMany(ids => ids) ?? Enumerable.Empty<Guid>(), cancellationToken);
        if (peopleExist.IsFailure)
            return Result.Failure(peopleExist.Error);

        var updateResult = project.UpdateTask(
            actor,
            project.AncestryRoles(),
            task.Id,
            request.Name,
            request.Description,
            request.Status,
            request.Priority,
            request.Progress,
            request.ParentId,
            request.PlannedDateRange,
            request.PlannedDate,
            request.EstimatedEffortHours,
            roles,
            _dateTimeProvider.Now);
        if (updateResult.IsFailure)
        {
            return HandleDomainFailure(project, updateResult);
        }

        if (request.DeliverableIds is not null)
        {
            var linkResult = project.SetTaskDeliverables(actor, project.AncestryRoles(), task.Id, deliverableIds);
            if (linkResult.IsFailure)
            {
                return HandleDomainFailure(project, linkResult);
            }
        }

        await _ppmDbContext.SaveChangesAsync(cancellationToken);
        if (unitOfWork is not null)
            await unitOfWork.CommitAsync(cancellationToken);

        _logger.LogInformation("Project task {TaskId} updated successfully.", task.Id);

        return Result.Success();
    }

    private async Task<HashSet<Guid>> GetDescendantIds(Guid taskId, CancellationToken cancellationToken)
    {
        var descendants = new HashSet<Guid>();
        var children = await _ppmDbContext.ProjectTasks
            .Where(t => t.ParentId == taskId)
            .Select(t => t.Id)
            .ToListAsync(cancellationToken);

        foreach (var childId in children)
        {
            descendants.Add(childId);
            var childDescendants = await GetDescendantIds(childId, cancellationToken);
            descendants.UnionWith(childDescendants);
        }

        return descendants;
    }

    /// <summary>
    /// The roles the command asks for: null when it names no assignees (leave them as they are), an empty
    /// dictionary for an explicit empty list (clear them).
    /// </summary>
    private static Dictionary<TaskRole, HashSet<Guid>>? GetRoles(UpdateProjectTaskCommand request)
    {
        if (request.AssigneeIds is null)
        {
            return null;
        }

        Dictionary<TaskRole, HashSet<Guid>> roles = [];

        if (request.AssigneeIds.Count != 0)
        {
            roles.Add(TaskRole.Assignee, [.. request.AssigneeIds]);
        }

        return roles;
    }

    private Result HandleDomainFailure(Project project, Result errorResult)
    {
        _logger.LogError("Unable to update project task. Error message: {Error}", errorResult.Error);
        return Result.Failure(errorResult.Error);
    }
}
