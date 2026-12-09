using Wayd.Planning.Application.StoryMaps.Commands;
using Wayd.Planning.Application.StoryMaps.Dtos;

namespace Wayd.Web.Api.Models.Planning.StoryMaps;

/// <summary>
/// A new task (story card) under a story map step.
/// </summary>
public class AddTaskRequest
{
    /// <summary>Id of the step the task belongs to; required.</summary>
    public Guid StepId { get; set; }

    /// <summary>The task's title; required, at most 128 characters.</summary>
    public string Title { get; set; } = default!;

    /// <summary>Id of the swim lane to place the task in; omitted or null places it in the default swim lane.</summary>
    public Guid? SwimLaneId { get; set; }

    public AddTaskCommand ToCommand(Guid storyMapId) => new(storyMapId, StepId, Title, SwimLaneId);
}

public sealed class AddTaskRequestValidator : CustomValidator<AddTaskRequest>
{
    public AddTaskRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;
        RuleFor(r => r.StepId).NotEmpty();
        RuleFor(r => r.Title).NotEmpty().MaximumLength(128);
    }
}

/// <summary>
/// The full replacement title and description for a story map task.
/// </summary>
public class UpdateTaskRequest
{
    /// <summary>The task's title; required, at most 128 characters.</summary>
    public string Title { get; set; } = default!;

    /// <summary>The task's description, at most 2048 characters; null or omitted clears it.</summary>
    public string? Description { get; set; }

    public UpdateTaskCommand ToCommand(Guid storyMapId, Guid taskId) => new(storyMapId, taskId, Title, Description);
}

public sealed class UpdateTaskRequestValidator : CustomValidator<UpdateTaskRequest>
{
    public UpdateTaskRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;
        RuleFor(r => r.Title).NotEmpty().MaximumLength(128);
        RuleFor(r => r.Description).MaximumLength(2048);
    }
}

/// <summary>
/// The new title for a story map task, leaving its description unchanged.
/// </summary>
public class RenameTaskRequest
{
    /// <summary>The task's title; required, at most 128 characters.</summary>
    public string Title { get; set; } = default!;

    public RenameTaskCommand ToCommand(Guid storyMapId, Guid taskId) => new(storyMapId, taskId, Title);
}

public sealed class RenameTaskRequestValidator : CustomValidator<RenameTaskRequest>
{
    public RenameTaskRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;
        RuleFor(r => r.Title).NotEmpty().MaximumLength(128);
    }
}

/// <summary>
/// The new description for a story map task, leaving its title unchanged.
/// </summary>
public class SetTaskDescriptionRequest
{
    /// <summary>The task's description, at most 2048 characters; null or omitted clears it.</summary>
    public string? Description { get; set; }

    public SetTaskDescriptionCommand ToCommand(Guid storyMapId, Guid taskId) => new(storyMapId, taskId, Description);
}

public sealed class SetTaskDescriptionRequestValidator : CustomValidator<SetTaskDescriptionRequest>
{
    public SetTaskDescriptionRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;
        RuleFor(r => r.Description).MaximumLength(2048);
    }
}

/// <summary>
/// Where to move a story map task: a step, a swim lane, and its position in the cell where they cross.
/// </summary>
public class MoveTaskRequest
{
    /// <summary>Id of the step to move the task to; required, and may be its current step.</summary>
    public Guid TargetStepId { get; set; }

    /// <summary>Id of the swim lane to move the task to; required, and may be its current swim lane.</summary>
    public Guid TargetSwimLaneId { get; set; }

    /// <summary>
    /// The task's 0-based position among the tasks in the target step and swim lane; a value past the end places
    /// it last.
    /// </summary>
    public int NewOrder { get; set; }

    public MoveTaskCommand ToCommand(Guid storyMapId, Guid taskId) => new(storyMapId, taskId, TargetStepId, TargetSwimLaneId, NewOrder);
}

public sealed class MoveTaskRequestValidator : CustomValidator<MoveTaskRequest>
{
    public MoveTaskRequestValidator()
    {
        RuleFor(r => r.TargetStepId).NotEmpty();
        RuleFor(r => r.TargetSwimLaneId).NotEmpty();
    }
}

/// <summary>
/// The complete set of personas tagged on a story map task; it replaces the current set.
/// </summary>
public class SetTaskPersonasRequest
{
    /// <summary>
    /// Every persona tagged on the task, replacing the current set.
    /// </summary>
    /// <remarks>A mutable list so a JSON Patch can append to it.</remarks>
    public List<Guid> PersonaIds { get; set; } = [];

    public SetTaskPersonasCommand ToCommand(Guid storyMapId, Guid taskId) => new(storyMapId, taskId, PersonaIds);

    /// <summary>
    /// The personas <paramref name="dto"/> is tagged with now: the record a JSON Patch is applied to.
    /// </summary>
    public static SetTaskPersonasRequest FromDto(StoryMapTaskDto dto) => new() { PersonaIds = [.. dto.PersonaIds] };
}

/// <summary>
/// Rejects an empty persona id, so a malformed patch fails validation rather than in the domain.
/// </summary>
public sealed class SetTaskPersonasRequestValidator : CustomValidator<SetTaskPersonasRequest>
{
    public SetTaskPersonasRequestValidator()
    {
        RuleFor(r => r.PersonaIds)
            .NotNull()
            .Must(ids => ids is null || ids.All(id => id != Guid.Empty))
            .WithMessage("PersonaIds cannot contain empty GUIDs.");
    }
}
