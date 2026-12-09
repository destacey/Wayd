using Wayd.Planning.Domain.Models.StoryMaps;

namespace Wayd.Planning.Application.StoryMaps.Dtos;

/// <summary>A swim lane on a story map: a horizontal slice holding tasks that belong together, such as a release or a priority tier.</summary>
public sealed record StoryMapSwimLaneDto : IMapFrom<SwimLane>
{
    /// <summary>The swim lane's id.</summary>
    public Guid Id { get; set; }
    /// <summary>The swim lane's name. The default lane is named Tasks.</summary>
    public required string Name { get; set; }
    /// <summary>The lane's position on the map, top to bottom; the default lane is always 0.</summary>
    public int Order { get; set; }
    /// <summary>Whether this is the lane every map starts with, where new tasks land. It cannot be renamed, moved or removed.</summary>
    public bool IsDefault { get; set; }
    /// <summary>A descriptive start date for the lane, or null when none is set. It is not validated and changes nothing.</summary>
    public LocalDate? StartDate { get; set; }
    /// <summary>A descriptive end date for the lane, or null when none is set. It is not validated and changes nothing.</summary>
    public LocalDate? EndDate { get; set; }
}
