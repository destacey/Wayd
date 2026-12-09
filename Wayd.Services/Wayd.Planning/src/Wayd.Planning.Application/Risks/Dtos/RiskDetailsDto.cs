using Wayd.Common.Application.Dtos;
using Wayd.Planning.Application.Models;

namespace Wayd.Planning.Application.Risks.Dtos;

/// <summary>A risk in full, with its assessment and response. Returned when one risk is fetched.</summary>
public class RiskDetailsDto : IMapFrom<Risk>
{
    /// <summary>The risk's id.</summary>
    public Guid Id { get; set; }
    /// <summary>The risk's numeric key, an alternate to its <c>id</c>.</summary>
    public int Key { get; set; }
    /// <summary>The risk in a line.</summary>
    public required string Summary { get; set; }
    /// <summary>The risk in detail, or null when none was given.</summary>
    public string? Description { get; set; }
    /// <summary>The team or team of teams the risk belongs to, or null when it belongs to none.</summary>
    public PlanningTeamNavigationDto? Team { get; set; }
    /// <summary>When the risk was reported.</summary>
    public Instant ReportedOn { get; set; }
    /// <summary>The employee who reported the risk.</summary>
    public required NavigationDto ReportedBy { get; set; }
    /// <summary>The risk's status: Open or Closed.</summary>
    public required SimpleNavigationDto Status { get; set; }
    /// <summary>The risk's ROAM category: Resolved, Owned, Accepted or Mitigated.</summary>
    public required SimpleNavigationDto Category { get; set; }
    /// <summary>How much harm the risk would do if it happened: Low, Medium or High.</summary>
    public required SimpleNavigationDto Impact { get; set; }
    /// <summary>How likely the risk is to happen: Low, Medium or High.</summary>
    public required SimpleNavigationDto Likelihood { get; set; }
    /// <summary>
    /// The risk's overall grade, worked out from <c>impact</c> and <c>likelihood</c>: High when either is High and the
    /// other is at least Medium, Medium when both are Medium or one is Low and the other High, otherwise Low.
    /// </summary>
    public required SimpleNavigationDto Exposure { get; set; }
    /// <summary>The employee responsible for managing the risk, or null when no one is assigned.</summary>
    public NavigationDto? Assignee { get; set; }
    /// <summary>The calendar date the risk is next to be reviewed, or null when none is set.</summary>
    public LocalDate? FollowUpDate { get; set; }
    /// <summary>What has been done to keep the risk from happening, or null when nothing is recorded.</summary>
    public string? Response { get; set; }
    /// <summary>When the risk was closed, or null while it is open.</summary>
    public Instant? ClosedDate { get; set; }

    public void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<Risk, RiskDetailsDto>()
            .Map(dest => dest.ReportedBy, src => NavigationDto.Create(src.ReportedBy.Id, src.ReportedBy.Key, src.ReportedBy.Name.DisplayName))
            .Map(dest => dest.Status, src => SimpleNavigationDto.FromEnum(src.Status))
            .Map(dest => dest.Category, src => SimpleNavigationDto.FromEnum(src.Category))
            .Map(dest => dest.Impact, src => SimpleNavigationDto.FromEnum(src.Impact))
            .Map(dest => dest.Likelihood, src => SimpleNavigationDto.FromEnum(src.Likelihood))
            .Map(dest => dest.Exposure, src => SimpleNavigationDto.FromEnum(src.Exposure))
            .Map(dest => dest.Assignee, src => src.Assignee == null ? null : NavigationDto.Create(src.Assignee.Id, src.Assignee.Key, src.Assignee.Name.DisplayName));
    }
}
