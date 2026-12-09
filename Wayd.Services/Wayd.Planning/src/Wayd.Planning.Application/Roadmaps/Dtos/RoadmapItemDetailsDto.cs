using System.Text.Json.Serialization;
using Wayd.Common.Application.Dtos;
using Wayd.Planning.Domain.Models.Roadmaps;

namespace Wayd.Planning.Application.Roadmaps.Dtos;

/// <summary>
/// An item on a roadmap in full. The <c>$type</c> discriminator says which kind it is: <c>activity</c>,
/// <c>milestone</c> or <c>timebox</c>, each adding its own dates; <c>roadmap-item</c> for an item of no known kind.
/// </summary>
[JsonDerivedType(typeof(RoadmapItemDetailsDto), typeDiscriminator: "roadmap-item")]
[JsonDerivedType(typeof(RoadmapActivityDetailsDto), typeDiscriminator: "activity")]
[JsonDerivedType(typeof(RoadmapMilestoneDetailsDto), typeDiscriminator: "milestone")]
[JsonDerivedType(typeof(RoadmapTimeboxDetailsDto), typeDiscriminator: "timebox")]
public record RoadmapItemDetailsDto : IMapFrom<BaseRoadmapItem>
{
    /// <summary>
    /// The roadmap item Id.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// The roadmap Id.
    /// </summary>
    public Guid RoadmapId { get; set; }

    /// <summary>
    /// The name of the roadmap item.
    /// </summary>
    public required string Name { get; set; }

    /// <summary>
    /// The description of the roadmap item.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// The type of roadmap item.
    /// </summary>
    public required SimpleNavigationDto Type { get; set; }

    /// <summary>
    /// The parent roadmap activity.
    /// </summary>
    public RoadmapActivityNavigationDto? Parent { get; set; }

    /// <summary>
    /// The color of the roadmap item. Must be a valid hex color code.
    /// </summary>
    public string? Color { get; set; }

    public virtual void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<BaseRoadmapItem, RoadmapItemDetailsDto>()
            .Include<RoadmapActivity, RoadmapActivityDetailsDto>()
            .Include<RoadmapMilestone, RoadmapMilestoneDetailsDto>()
            .Include<RoadmapTimebox, RoadmapTimeboxDetailsDto>()
            .Map(dest => dest.Type, src => SimpleNavigationDto.FromEnum(src.Type));
    }
}
