using Wayd.Planning.Domain.Models.Roadmaps;

namespace Wayd.Planning.Application.Roadmaps.Dtos;

/// <summary>A reference to a roadmap activity, such as the parent of a roadmap item.</summary>
public record RoadmapActivityNavigationDto : IMapFrom<RoadmapActivity>
{
    /// <summary>The activity's id.</summary>
    public Guid Id { get; set; }
    /// <summary>The activity's name.</summary>
    public required string Name { get; set; }
}
