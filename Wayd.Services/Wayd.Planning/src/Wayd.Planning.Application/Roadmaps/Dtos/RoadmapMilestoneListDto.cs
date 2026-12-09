using Wayd.Planning.Domain.Models.Roadmaps;

namespace Wayd.Planning.Application.Roadmaps.Dtos;

/// <summary>A roadmap milestone in a list or tree of items: a single day that marks a point on the roadmap. Its <c>$type</c> is <c>milestone</c>.</summary>
public sealed record RoadmapMilestoneListDto : RoadmapItemListDto, IMapFrom<RoadmapMilestone>
{
    /// <summary>
    /// The Roadmap Milestone date.
    /// </summary>
    public required LocalDate Date { get; set; }

    public override void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<RoadmapMilestone, RoadmapMilestoneListDto>()
            .Inherits<BaseRoadmapItem, RoadmapItemListDto>()
            .Map(dest => dest.Date, src => src.Date);
    }
}
