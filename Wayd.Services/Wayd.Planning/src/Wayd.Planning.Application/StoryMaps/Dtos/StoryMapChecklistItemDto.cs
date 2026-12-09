using Wayd.Planning.Domain.Models.StoryMaps;

namespace Wayd.Planning.Application.StoryMaps.Dtos;

/// <summary>An item on a story map task's checklist: a short note to tick off, which never appears on the map as a card of its own.</summary>
public sealed record StoryMapChecklistItemDto : IMapFrom<ChecklistItem>
{
    /// <summary>The checklist item's id.</summary>
    public Guid Id { get; set; }
    /// <summary>The checklist item's text.</summary>
    public required string Name { get; set; }
    /// <summary>Whether the item has been checked off.</summary>
    public bool IsChecked { get; set; }
    /// <summary>The item's position in the task's checklist, lowest first.</summary>
    public int Order { get; set; }
}
