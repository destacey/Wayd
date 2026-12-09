using Wayd.Planning.Domain.Models.StoryMaps;

namespace Wayd.Planning.Application.StoryMaps.Dtos;

/// <summary>A goal on a story map: what the user is trying to accomplish. Goals form the map's top row, and each holds the steps that accomplish it.</summary>
public sealed record StoryMapGoalDto : IMapFrom<Goal>
{
    /// <summary>The goal's id.</summary>
    public Guid Id { get; set; }
    /// <summary>The goal's name.</summary>
    public required string Name { get; set; }
    /// <summary>The goal's position on the map, left to right.</summary>
    public int Order { get; set; }
    /// <summary>The ids of the map's personas the goal is tagged with; see the map's <c>personas</c>.</summary>
    public required IReadOnlyList<Guid> PersonaIds { get; set; }
    /// <summary>The steps beneath the goal, in <c>order</c>. Empty when it has none.</summary>
    public required IReadOnlyList<StoryMapStepDto> Steps { get; set; }
}
