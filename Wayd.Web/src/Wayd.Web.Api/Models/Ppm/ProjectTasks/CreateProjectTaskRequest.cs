using Wayd.ProjectPortfolioManagement.Application.ProjectTasks.Commands;
using Wayd.ProjectPortfolioManagement.Domain.Enums;

namespace Wayd.Web.Api.Models.Ppm.ProjectTasks;

/// <summary>Creates a task or milestone in a project, under a stage or another task.</summary>
public sealed record CreateProjectTaskRequest
{
    /// <summary>
    /// The name of the task.
    /// </summary>
    public string Name { get; set; } = default!;

    /// <summary>
    /// A detailed description of the task (optional).
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// The type of task: 1 Task, 2 Milestone.
    /// </summary>
    public int TypeId { get; set; }

    /// <summary>
    /// The task's status: 1 Not Started, 2 In Progress, 3 Completed, 4 Canceled. A milestone cannot be In Progress.
    /// </summary>
    public int StatusId { get; set; }

    /// <summary>
    /// The task's priority: 1 Low, 2 Medium, 3 High.
    /// </summary>
    public int PriorityId { get; set; }

    /// <summary>
    /// The assignees of the project task.
    /// </summary>
    public List<Guid>? AssigneeIds { get; set; } = [];

    /// <summary>
    /// The task's percent complete, 0 to 100. Required for a task; omit it for a milestone, whose progress follows
    /// its status.
    /// </summary>
    public decimal? Progress { get; set; }

    /// <summary>
    /// The ID of the parent stage or task. If it matches a stage, the task becomes a root task in that stage.
    /// If it matches a task, the new task becomes a child of that task and inherits the stage.
    /// </summary>
    public Guid ParentId { get; set; }

    /// <summary>
    /// The planned start date for the task (for tasks, not milestones).
    /// </summary>
    public LocalDate? PlannedStart { get; set; }

    /// <summary>
    /// The planned end date for the task (for tasks, not milestones).
    /// </summary>
    public LocalDate? PlannedEnd { get; set; }

    /// <summary>
    /// The planned date for a milestone (for milestones only).
    /// </summary>
    public LocalDate? PlannedDate { get; set; }

    /// <summary>
    /// The estimated effort in hours (optional).
    /// </summary>
    public decimal? EstimatedEffortHours { get; set; }

    /// <summary>
    /// The deliverables of the same project the task serves, by id (optional).
    /// </summary>
    public List<Guid>? DeliverableIds { get; set; }

    /// <summary>
    /// The task's 1-based position among its parent's children (optional). Omit it to place the task last; a
    /// position past the end also places it last.
    /// </summary>
    public int? Order { get; set; }

    /// <summary>
    /// The create command for this request in the given project.
    /// </summary>
    public CreateProjectTaskCommand ToCreateProjectTaskCommand(Guid projectId)
    {
        var plannedDateRange = PlannedStart is null || PlannedEnd is null
            ? null
            : new FlexibleDateRange((LocalDate)PlannedStart, (LocalDate)PlannedEnd);

        return new CreateProjectTaskCommand(
            projectId,
            Name,
            Description,
            (ProjectTaskType)TypeId,
            (ProjectPortfolioManagement.Domain.Enums.TaskStatus)StatusId,
            (TaskPriority)PriorityId,
            Progress.HasValue ? new Progress(Progress.Value) : null,
            ParentId,
            plannedDateRange,
            PlannedDate,
            EstimatedEffortHours,
            AssigneeIds,
            DeliverableIds,
            Order
        );
    }
}

public sealed class CreateProjectTaskRequestValidator : CustomValidator<CreateProjectTaskRequest>
{
    public CreateProjectTaskRequestValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(128);

        RuleFor(x => x.Description)
            .MaximumLength(2048);

        RuleFor(x => x.TypeId)
            .Must(type => Enum.IsDefined(typeof(ProjectTaskType), type))
            .WithMessage("Invalid task type.");

        RuleFor(x => x.StatusId)
            .Must(status => Enum.IsDefined(typeof(ProjectPortfolioManagement.Domain.Enums.TaskStatus), status))
            .WithMessage("Invalid task status.");

        RuleFor(x => x.PriorityId)
            .Must(priority => Enum.IsDefined(typeof(TaskPriority), priority))
            .WithMessage("Invalid task priority.");

        RuleFor(x => x.AssigneeIds)
            .Must(ids => ids == null || ids.All(id => id != Guid.Empty))
            .WithMessage("AssigneeIds cannot contain empty GUIDs.");

        RuleFor(x => x.DeliverableIds)
            .Must(ids => ids == null || ids.All(id => id != Guid.Empty))
            .WithMessage("DeliverableIds cannot contain empty GUIDs.");

        RuleFor(x => x.Progress)
            .NotNull()
            .When(x => x.TypeId == (int)ProjectTaskType.Task)
            .WithMessage("Progress is required for tasks.");

        RuleFor(x => x.Progress)
            .Null()
            .When(x => x.TypeId == (int)ProjectTaskType.Milestone)
            .WithMessage("Progress is not applicable for milestones.");

        RuleFor(x => x.ParentId)
            .NotEmpty()
            .WithMessage("ParentId is required and cannot be an empty GUID.");

        RuleFor(x => x.PlannedDate)
            .NotNull()
            .When(x => x.TypeId == (int)ProjectTaskType.Milestone)
            .WithMessage("PlannedDate is required for milestones.");

        RuleFor(x => x.PlannedStart)
            .Must((request, plannedStart) => request.TypeId != (int)ProjectTaskType.Milestone || (request.PlannedStart == null && request.PlannedEnd == null))
            .WithMessage("Milestones cannot have a planned date range.");

        RuleFor(x => x.PlannedDate)
            .Null()
            .When(x => x.TypeId == (int)ProjectTaskType.Task)
            .WithMessage("Tasks cannot have a single planned date. Use PlannedStart and PlannedEnd instead.");

        RuleFor(x => x.PlannedStart)
            .Must((request, plannedStart) => (request.PlannedStart == null && request.PlannedEnd == null) || (request.PlannedStart != null && request.PlannedEnd != null))
            .When(x => x.TypeId == (int)ProjectTaskType.Task)
            .WithMessage("PlannedStart and PlannedEnd must either both be null or both have a value.");

        RuleFor(x => x.PlannedEnd)
            .Must((request, plannedEnd) => request.PlannedStart == null || request.PlannedEnd == null || request.PlannedStart <= request.PlannedEnd)
            .When(x => x.TypeId == (int)ProjectTaskType.Task)
            .WithMessage("PlannedEnd must be greater than or equal to PlannedStart.");

        RuleFor(x => x.EstimatedEffortHours)
            .GreaterThan(0);

        RuleFor(x => x.Order)
            .GreaterThan(0)
            .When(x => x.Order.HasValue);
    }
}
