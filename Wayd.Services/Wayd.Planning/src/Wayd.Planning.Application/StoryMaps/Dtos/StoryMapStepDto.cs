using Wayd.Planning.Domain.Models.StoryMaps;

namespace Wayd.Planning.Application.StoryMaps.Dtos;

/// <summary>A step on a story map: how the user accomplishes a goal. Steps sit beneath their goal and hold the tasks that make them possible.</summary>
public sealed record StoryMapStepDto : IMapFrom<Step>
{
    /// <summary>The step's id.</summary>
    public Guid Id { get; set; }
    /// <summary>The id of the goal the step sits beneath.</summary>
    public Guid GoalId { get; set; }
    /// <summary>The step's name.</summary>
    public required string Name { get; set; }
    /// <summary>The step's position beneath its goal, left to right.</summary>
    public int Order { get; set; }
    /// <summary>The ids of the map's personas the step is tagged with; see the map's <c>personas</c>.</summary>
    public required IReadOnlyList<Guid> PersonaIds { get; set; }
    /// <summary>
    /// The tasks beneath the step across every swim lane, grouped by swim lane and in <c>order</c> within each. The
    /// groups are not in the lanes' board order: sort by the lane's <c>order</c> to lay them out.
    /// </summary>
    public required IReadOnlyList<StoryMapTaskDto> Tasks { get; set; }
}
