using Wayd.ProjectPortfolioManagement.Application.ProjectTasks.Commands;

namespace Wayd.Web.Api.Models.Ppm.ProjectTasks;

/// <summary>Moves a task, with its subtasks, to another parent stage or task, or reorders it among its siblings; nothing else about the task changes. <c>taskId</c> must match the task id in the route.</summary>
public sealed record UpdateProjectTaskPlacementRequest
{
    /// <summary>
    /// The ID of the task.
    /// </summary>
    public Guid TaskId { get; set; }

    /// <summary>
    /// The ID of the parent stage or task. If it matches a stage, the task becomes a root task in that stage.
    /// If it matches a task, the task becomes a child of that task. Refused when the task's dependencies would then
    /// form a loop or link a task to its own summary task or subtask.
    /// </summary>
    public Guid ParentId { get; set; }

    /// <summary>
    /// The task's 1-based position among its parent's children, or null to place it last.
    /// </summary>
    public int? Order { get; set; }

    public UpdateProjectTaskPlacementCommand ToUpdateProjectTaskPlacementCommand(Guid projectId)
        => new(projectId, TaskId, ParentId, Order);
}

public sealed class UpdateProjectTaskPlacementRequestValidator : CustomValidator<UpdateProjectTaskPlacementRequest>
{
    public UpdateProjectTaskPlacementRequestValidator()
    {
        RuleFor(x => x.TaskId)
            .NotEmpty();

        RuleFor(x => x.ParentId)
            .NotEmpty()
            .WithMessage("ParentId is required and cannot be an empty GUID.");

        RuleFor(x => x.Order)
            .GreaterThan(0)
                .WithMessage("Order must be greater than 0 when specified.");
    }
}
