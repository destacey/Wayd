using Wayd.Common.Application.Employees.Dtos;
using Wayd.Common.Extensions;
using Wayd.Planning.Application.Models;

namespace Wayd.Planning.Application.Risks.Dtos;

/// <summary>A risk in a list of risks.</summary>
public class RiskListDto : IMapFrom<Risk>
{
    /// <summary>The risk's id.</summary>
    public Guid Id { get; set; }
    /// <summary>The risk's numeric key, an alternate to its <c>id</c>.</summary>
    public int Key { get; set; }
    /// <summary>The risk in a line.</summary>
    public required string Summary { get; set; }
    /// <summary>The team or team of teams the risk belongs to, or null when it belongs to none.</summary>
    public PlanningTeamNavigationDto? Team { get; set; }
    /// <summary>When the risk was reported.</summary>
    public Instant ReportedOn { get; set; }
    /// <summary>The risk's status, by display name: Open or Closed.</summary>
    public required string Status { get; set; }
    /// <summary>The risk's ROAM category, by display name: Resolved, Owned, Accepted or Mitigated.</summary>
    public required string Category { get; set; }
    /// <summary>The risk's overall grade from its impact and likelihood, by display name: Low, Medium or High.</summary>
    public required string Exposure { get; set; }
    /// <summary>The employee responsible for managing the risk, or null when no one is assigned.</summary>
    public EmployeeNavigationDto? Assignee { get; set; }
    /// <summary>The calendar date the risk is next to be reviewed, or null when none is set.</summary>
    public LocalDate? FollowUpDate { get; set; }

    public void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<Risk, RiskListDto>()
            .Map(dest => dest.Status, src => src.Status.GetDisplayName())
            .Map(dest => dest.Category, src => src.Category.GetDisplayName())
            .Map(dest => dest.Exposure, src => src.Exposure.GetDisplayName())
            .Map(dest => dest.Assignee, src => src.Assignee == null ? null : EmployeeNavigationDto.From(src.Assignee));
    }
}
