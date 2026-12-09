using Wayd.Planning.Application.StoryMaps.Commands;

namespace Wayd.Web.Api.Models.Planning.StoryMaps;

/// <summary>
/// A new checklist item on a story map task.
/// </summary>
public class AddChecklistItemRequest
{
    /// <summary>The checklist item's text; required, at most 128 characters.</summary>
    public string Name { get; set; } = default!;

    public AddChecklistItemCommand ToCommand(Guid storyMapId, Guid taskId) => new(storyMapId, taskId, Name);
}

public sealed class AddChecklistItemRequestValidator : CustomValidator<AddChecklistItemRequest>
{
    public AddChecklistItemRequestValidator()
    {
        // Matches the command validator, and the task-title limit a promoted item has to fit.
        RuleFor(r => r.Name).NotEmpty().MaximumLength(128);
    }
}

/// <summary>
/// The new text for a checklist item on a story map task.
/// </summary>
public class RenameChecklistItemRequest
{
    /// <summary>The checklist item's text; required, at most 128 characters.</summary>
    public string Name { get; set; } = default!;

    public RenameChecklistItemCommand ToCommand(Guid storyMapId, Guid taskId, Guid itemId) => new(storyMapId, taskId, itemId, Name);
}

public sealed class RenameChecklistItemRequestValidator : CustomValidator<RenameChecklistItemRequest>
{
    public RenameChecklistItemRequestValidator()
    {
        RuleFor(r => r.Name).NotEmpty().MaximumLength(128);
    }
}

/// <summary>
/// Whether a checklist item on a story map task is checked off.
/// </summary>
public class SetChecklistItemCheckedRequest
{
    /// <summary>True to check the item off, false to uncheck it.</summary>
    public bool IsChecked { get; set; }

    public SetChecklistItemCheckedCommand ToCommand(Guid storyMapId, Guid taskId, Guid itemId) => new(storyMapId, taskId, itemId, IsChecked);
}
