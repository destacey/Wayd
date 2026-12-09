using Wayd.Planning.Application.StoryMaps.Commands;

namespace Wayd.Web.Api.Models.Planning.StoryMaps;

/// <summary>
/// A new step under a story map goal, added after the goal's existing steps.
/// </summary>
public class AddStepRequest
{
    /// <summary>Id of the goal the step belongs to; required.</summary>
    public Guid GoalId { get; set; }

    /// <summary>The step's name; required, at most 128 characters.</summary>
    public string Name { get; set; } = default!;

    public AddStepCommand ToCommand(Guid storyMapId) => new(storyMapId, GoalId, Name);
}

public sealed class AddStepRequestValidator : CustomValidator<AddStepRequest>
{
    public AddStepRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;
        RuleFor(r => r.GoalId).NotEmpty();
        RuleFor(r => r.Name).NotEmpty().MaximumLength(128);
    }
}

/// <summary>
/// The new name for a story map step.
/// </summary>
public class RenameStepRequest
{
    /// <summary>The step's name; required, at most 128 characters.</summary>
    public string Name { get; set; } = default!;

    public RenameStepCommand ToCommand(Guid storyMapId, Guid stepId) => new(storyMapId, stepId, Name);
}

public sealed class RenameStepRequestValidator : CustomValidator<RenameStepRequest>
{
    public RenameStepRequestValidator()
    {
        RuleFor(r => r.Name).NotEmpty().MaximumLength(128);
    }
}

/// <summary>
/// The new position of a step within its goal.
/// </summary>
public class ReorderStepRequest
{
    /// <summary>The step's 0-based position among its goal's steps; a value past the end places it last.</summary>
    public int NewOrder { get; set; }

    public ReorderStepCommand ToCommand(Guid storyMapId, Guid stepId) => new(storyMapId, stepId, NewOrder);
}

/// <summary>
/// Where to move a story map step: a goal, and its position among that goal's steps. The step's tasks move
/// with it.
/// </summary>
public class MoveStepRequest
{
    /// <summary>Id of the goal to move the step into; required. Its current goal just reorders it.</summary>
    public Guid TargetGoalId { get; set; }

    /// <summary>The step's 0-based position among the target goal's steps; a value past the end places it last.</summary>
    public int NewOrder { get; set; }

    public MoveStepCommand ToCommand(Guid storyMapId, Guid stepId) => new(storyMapId, stepId, TargetGoalId, NewOrder);
}

public sealed class MoveStepRequestValidator : CustomValidator<MoveStepRequest>
{
    public MoveStepRequestValidator()
    {
        RuleFor(r => r.TargetGoalId).NotEmpty();
    }
}
