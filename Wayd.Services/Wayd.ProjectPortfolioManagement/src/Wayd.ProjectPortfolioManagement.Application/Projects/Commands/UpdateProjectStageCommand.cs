using Wayd.ProjectPortfolioManagement.Domain.Enums;
using Wayd.ProjectPortfolioManagement.Domain.Models;
using TaskStatus = Wayd.ProjectPortfolioManagement.Domain.Enums.TaskStatus;

namespace Wayd.ProjectPortfolioManagement.Application.Projects.Commands;

public sealed record UpdateProjectStageCommand(
    Guid ProjectId,
    Guid StageId,
    string Description,
    int Status,
    LocalDate? PlannedStart,
    LocalDate? PlannedEnd,
    decimal Progress,
    List<Guid>? AssigneeIds) : ICommand, IRequireLinkedEmployee;

public sealed class UpdateProjectStageCommandValidator : CustomValidator<UpdateProjectStageCommand>
{
    public UpdateProjectStageCommandValidator()
    {
        RuleFor(x => x.ProjectId).NotEmpty();
        RuleFor(x => x.StageId).NotEmpty();
        RuleFor(x => x.Description).NotEmpty().MaximumLength(1024);
        RuleFor(x => x.Status).Must(s => Enum.IsDefined(typeof(TaskStatus), s))
            .WithMessage("Invalid status value.");
        RuleFor(x => x.Progress).InclusiveBetween(0, 100);
    }
}

public sealed class UpdateProjectStageCommandHandler(
    IProjectPortfolioManagementDbContext ppmDbContext,
    ICurrentPrincipal currentPrincipal,
    ICurrentUser currentUser,
    ILogger<UpdateProjectStageCommandHandler> logger)
    : ICommandHandler<UpdateProjectStageCommand>
{
    private readonly IProjectPortfolioManagementDbContext _ppmDbContext = ppmDbContext;
    private readonly ICurrentPrincipal _currentPrincipal = currentPrincipal;
    private readonly ICurrentUser _currentUser = currentUser;
    private readonly ILogger<UpdateProjectStageCommandHandler> _logger = logger;

    public async Task<Result> Handle(UpdateProjectStageCommand request, CancellationToken cancellationToken)
    {
        var actor = await _currentPrincipal.ResolvePpmActor(_currentUser, cancellationToken);

        var project = await _ppmDbContext.Projects
            .AsSplitQuery()
            .Include(p => p.Stages)
            .ThenInclude(p => p.Roles)
            .Include(p => p.Tasks)
            .Include(p => p.Roles)
            .Include(p => p.Portfolio).ThenInclude(p => p!.Roles)
            .Include(p => p.Program).ThenInclude(p => p!.Roles)
            .FirstOrDefaultAsync(p => p.Id == request.ProjectId, cancellationToken);

        if (project is null)
        {
            _logger.LogInformation("Project {ProjectId} not found.", request.ProjectId);
            return Result.Failure($"Project {request.ProjectId} not found.");
        }

        var stage = project.Stages.FirstOrDefault(p => p.Id == request.StageId);
        if (stage is null)
        {
            _logger.LogInformation("Project Stage {StageId} not found for Project {ProjectId}.", request.StageId, request.ProjectId);
            return Result.Failure($"Project Stage {request.StageId} not found.");
        }

        Dictionary<ProjectStageRole, HashSet<Guid>>? updatedRoles = null;
        if (request.AssigneeIds is not null)
        {
            var assigneesExist = await _ppmDbContext.EnsureEmployeesExist(request.AssigneeIds, cancellationToken);
            if (assigneesExist.IsFailure)
                return Result.Failure(assigneesExist.Error);

            updatedRoles = new Dictionary<ProjectStageRole, HashSet<Guid>>
            {
                { ProjectStageRole.Assignee, [.. request.AssigneeIds] }
            };
        }

        FlexibleDateRange? dateRange = request.PlannedStart.HasValue && request.PlannedEnd.HasValue
            ? new FlexibleDateRange(request.PlannedStart.Value, request.PlannedEnd.Value)
            : null;

        var updateResult = project.UpdateStage(
            actor,
            project.AncestryRoles(),
            stage.Id,
            request.Description,
            (TaskStatus)request.Status,
            dateRange,
            new Progress(request.Progress),
            updatedRoles);
        if (updateResult.IsFailure)
            return HandleDomainFailure(updateResult);

        await _ppmDbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Project Stage {StageId} updated for Project {ProjectId}.", request.StageId, request.ProjectId);

        return Result.Success();
    }

    private Result HandleDomainFailure(Result errorResult)
    {
        _logger.LogError("Unable to update project stage. Error message: {Error}", errorResult.Error);
        return Result.Failure(errorResult.Error);
    }
}
