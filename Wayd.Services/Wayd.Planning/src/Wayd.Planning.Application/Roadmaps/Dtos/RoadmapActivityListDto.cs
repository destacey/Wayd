using Wayd.Planning.Domain.Models.Roadmaps;

namespace Wayd.Planning.Application.Roadmaps.Dtos;

/// <summary>A roadmap activity in a roadmap's item tree: a dated span of work that can hold activities, milestones and timeboxes beneath it. Its <c>$type</c> is <c>activity</c>.</summary>
public sealed record RoadmapActivityListDto : RoadmapItemListDto, IMapFrom<RoadmapActivity>
{
    /// <summary>
    /// The Roadmap Activity start date.
    /// </summary>
    public required LocalDate Start { get; set; }

    /// <summary>
    /// The Roadmap Activity end date.
    /// </summary>
    public required LocalDate End { get; set; }

    /// <summary>
    /// The order of the Roadmap Activity within its parent.
    /// </summary>
    public int Order { get; set; }

    /// <summary>The items directly beneath the activity: activities by <c>order</c> and then the rest. Empty when it has none.</summary>
    public List<RoadmapItemListDto> Children { get; set; } = [];

    public override void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<RoadmapActivity, RoadmapActivityListDto>()
            .Inherits<BaseRoadmapItem, RoadmapItemListDto>()
            .Map(dest => dest.Start, src => src.DateRange.Start)
            .Map(dest => dest.End, src => src.DateRange.End);
    }
}
