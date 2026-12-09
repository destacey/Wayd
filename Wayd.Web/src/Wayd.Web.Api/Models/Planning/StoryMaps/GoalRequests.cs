using Wayd.Planning.Application.StoryMaps.Commands;

namespace Wayd.Web.Api.Models.Planning.StoryMaps;

/// <summary>
/// A new goal on a story map, created empty.
/// </summary>
public class AddGoalRequest
{
    /// <summary>The goal's name; required, at most 128 characters.</summary>
    public string Name { get; set; } = default!;

    public AddGoalCommand ToCommand(Guid storyMapId) => new(storyMapId, Name);
}

public sealed class AddGoalRequestValidator : CustomValidator<AddGoalRequest>
{
    public AddGoalRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;
        RuleFor(r => r.Name).NotEmpty().MaximumLength(128);
    }
}

/// <summary>
/// The new name for a story map goal.
/// </summary>
public class RenameGoalRequest
{
    /// <summary>The goal's name; required, at most 128 characters.</summary>
    public string Name { get; set; } = default!;

    public RenameGoalCommand ToCommand(Guid storyMapId, Guid goalId) => new(storyMapId, goalId, Name);
}

public sealed class RenameGoalRequestValidator : CustomValidator<RenameGoalRequest>
{
    public RenameGoalRequestValidator()
    {
        RuleFor(r => r.Name).NotEmpty().MaximumLength(128);
    }
}

/// <summary>
/// The new position of a goal among the story map's goals.
/// </summary>
public class ReorderGoalRequest
{
    /// <summary>The goal's 0-based position among the map's goals; a value past the end places it last.</summary>
    public int NewOrder { get; set; }

    public ReorderGoalCommand ToCommand(Guid storyMapId, Guid goalId) => new(storyMapId, goalId, NewOrder);
}
