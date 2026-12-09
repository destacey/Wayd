using Wayd.Planning.Domain.Models.Roadmaps;

namespace Wayd.Planning.Application.Roadmaps.Dtos;

/// <summary>A roadmap milestone in full: a single day that marks a point on the roadmap. Its <c>$type</c> is <c>milestone</c>.</summary>
public sealed record RoadmapMilestoneDetailsDto : RoadmapItemDetailsDto, IMapFrom<RoadmapMilestone>
{
    /// <summary>
    /// The Roadmap Milestone date.
    /// </summary>
    public required LocalDate Date { get; set; }

    public override void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<RoadmapMilestone, RoadmapMilestoneDetailsDto>()
            .Inherits<BaseRoadmapItem, RoadmapItemDetailsDto>()
            .Map(dest => dest.Date, src => src.Date);
    }
}
