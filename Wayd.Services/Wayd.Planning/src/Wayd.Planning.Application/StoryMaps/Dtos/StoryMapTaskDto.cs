using Wayd.Planning.Domain.Models.StoryMaps;

namespace Wayd.Planning.Application.StoryMaps.Dtos;

/// <summary>A task on a story map: a card in the grid, in one step and one swim lane.</summary>
public sealed record StoryMapTaskDto : IMapFrom<StoryMapTask>
{
    /// <summary>The task's id.</summary>
    public Guid Id { get; set; }
    /// <summary>The id of the step the task sits beneath.</summary>
    public Guid StepId { get; set; }
    /// <summary>The id of the swim lane the task is in.</summary>
    public Guid SwimLaneId { get; set; }
    /// <summary>The task's title, shown on its card.</summary>
    public required string Title { get; set; }
    /// <summary>A free-form description of the task, or null when none was given.</summary>
    public string? Description { get; set; }
    /// <summary>The task's position within its step and swim lane, top to bottom.</summary>
    public int Order { get; set; }
    /// <summary>A number entered to reference a work item, or null when the task references none. It is not validated against any work item and is neither a work item's id nor its key; a number is linked to at most one task per map.</summary>
    public int? LinkedWorkItemId { get; set; }
    /// <summary>The ids of the map's personas the task is tagged with; see the map's <c>personas</c>.</summary>
    public required IReadOnlyList<Guid> PersonaIds { get; set; }
    /// <summary>The task's checklist items. Empty when it has none.</summary>
    public required IReadOnlyList<StoryMapChecklistItemDto> Checklist { get; set; }
    /// <summary>How many of the checklist items are checked off.</summary>
    public int ChecklistCompletedCount { get; set; }
    /// <summary>How many items the checklist has.</summary>
    public int ChecklistTotalCount { get; set; }

    public void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<StoryMapTask, StoryMapTaskDto>()
            .Map(dest => dest.ChecklistCompletedCount, src => src.CompletionCount.Completed)
            .Map(dest => dest.ChecklistTotalCount, src => src.CompletionCount.Total);
    }
}
