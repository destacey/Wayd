using Wayd.Planning.Domain.Models.Roadmaps;

namespace Wayd.Planning.Application.Roadmaps.Dtos;

/// <summary>A roadmap activity in full: a dated span of work that can hold activities, milestones and timeboxes beneath it. Its <c>$type</c> is <c>activity</c>.</summary>
public sealed record RoadmapActivityDetailsDto : RoadmapItemDetailsDto, IMapFrom<RoadmapActivity>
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

    /// <summary>The items directly beneath the activity: activities, milestones and timeboxes. Empty when it has none.</summary>
    public List<RoadmapItemDetailsDto> Children { get; set; } = [];

    public override void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<RoadmapActivity, RoadmapActivityDetailsDto>()
            .Inherits<BaseRoadmapItem, RoadmapItemDetailsDto>()
            .Map(dest => dest.Start, src => src.DateRange.Start)
            .Map(dest => dest.End, src => src.DateRange.End);
    }
}
