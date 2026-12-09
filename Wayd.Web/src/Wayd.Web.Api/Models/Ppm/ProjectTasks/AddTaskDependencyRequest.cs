namespace Wayd.Web.Api.Models.Ppm.ProjectTasks;

/// <summary>Adds a finish-to-start dependency between two tasks of the same project; <c>predecessorId</c> must match the task id in the route.</summary>
public sealed record AddTaskDependencyRequest
{
    /// <summary>
    /// The ID of the predecessor task (the task that must complete first).
    /// </summary>
    public Guid PredecessorId { get; set; }

    /// <summary>
    /// The ID of the successor task (the task that depends on the predecessor).
    /// </summary>
    public Guid SuccessorId { get; set; }
}

public sealed class AddTaskDependencyRequestValidator : CustomValidator<AddTaskDependencyRequest>
{
    public AddTaskDependencyRequestValidator()
    {
        RuleFor(x => x.PredecessorId)
            .NotEmpty()
            .WithMessage("PredecessorId is required.");

        RuleFor(x => x.SuccessorId)
            .NotEmpty()
            .WithMessage("SuccessorId is required.");

        RuleFor(x => x)
            .Must(x => x.PredecessorId != x.SuccessorId)
            .WithMessage("A task cannot depend on itself.");
    }
}
