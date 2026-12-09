using Wayd.Planning.Application.StoryMaps.Commands;

namespace Wayd.Web.Api.Models.Planning.StoryMaps;

/// <summary>
/// The work item to link a story map task to. A work item can be linked to at most one task per map.
/// </summary>
public class LinkWorkItemRequest
{
    /// <summary>
    /// Numeric id of the work item to link, greater than 0. It is stored as given: nothing checks that a work
    /// item with this id exists.
    /// </summary>
    public int WorkItemId { get; set; }

    public LinkWorkItemCommand ToCommand(Guid storyMapId, Guid taskId) => new(storyMapId, taskId, WorkItemId);
}

public sealed class LinkWorkItemRequestValidator : CustomValidator<LinkWorkItemRequest>
{
    public LinkWorkItemRequestValidator()
    {
        RuleFor(r => r.WorkItemId).GreaterThan(0);
    }
}
