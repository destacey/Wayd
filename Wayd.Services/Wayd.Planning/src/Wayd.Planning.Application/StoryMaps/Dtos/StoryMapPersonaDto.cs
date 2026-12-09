using Wayd.Planning.Domain.Models.StoryMaps;

namespace Wayd.Planning.Application.StoryMaps.Dtos;

/// <summary>A persona defined on one story map, which the map's goals, steps and tasks can be tagged with and the map filtered by.</summary>
public sealed record StoryMapPersonaDto : IMapFrom<Persona>
{
    /// <summary>The persona's id, as the <c>personaIds</c> of goals, steps and tasks name it.</summary>
    public Guid Id { get; set; }
    /// <summary>The persona's name.</summary>
    public required string Name { get; set; }
    /// <summary>A one-line description of the persona, or null when none was given.</summary>
    public string? Description { get; set; }
    /// <summary>The persona's color, as a hex code such as #4096FF, chosen from a fixed palette.</summary>
    public required string Color { get; set; }
    /// <summary>The persona's position in the map's persona list, lowest first.</summary>
    public int Order { get; set; }
}
