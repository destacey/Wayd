using Wayd.Common.Application.Dtos;
using Wayd.Common.Application.Employees.Dtos;
using Wayd.ProjectPortfolioManagement.Domain.Enums;
using Wayd.ProjectPortfolioManagement.Domain.Models;

namespace Wayd.ProjectPortfolioManagement.Application.Projects.Dtos;

/// <summary>A project stage in full, as returned when reading a single stage.</summary>
public sealed record ProjectStageDetailsDto : IMapFrom<ProjectStage>
{
    /// <summary>The project stage's id.</summary>
    public Guid Id { get; set; }
    /// <summary>The stage's name, copied from the project's lifecycle and not editable.</summary>
    public required string Name { get; set; }
    /// <summary>The stage's purpose. Defaults from the lifecycle but can be edited per project.</summary>
    public required string Description { get; set; }
    /// <summary>The stage's status: Not Started, In Progress, Completed or Canceled.</summary>
    public required SimpleNavigationDto Status { get; set; }
    /// <summary>The stage's position within the project, from the lifecycle and not editable.</summary>
    public int Order { get; set; }
    /// <summary>The first planned day (YYYY-MM-DD) of the stage. Null when the stage is unscheduled.</summary>
    public LocalDate? Start { get; set; }
    /// <summary>The last planned day (YYYY-MM-DD) of the stage, inclusive. Null when unscheduled or open-ended.</summary>
    public LocalDate? End { get; set; }
    /// <summary>The stage's progress as a percentage, 0 to 100.</summary>
    public decimal Progress { get; set; }
    /// <summary>The employees assigned to the stage.</summary>
    public List<EmployeeNavigationDto> Assignees { get; set; } = [];

    public void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<ProjectStage, ProjectStageDetailsDto>()
            .Map(dest => dest.Status, src => SimpleNavigationDto.FromEnum(src.Status))
            .Map(dest => dest.Start, src => src.DateRange != null ? src.DateRange.Start : (LocalDate?)null)
            .Map(dest => dest.End, src => src.DateRange != null ? src.DateRange.End : (LocalDate?)null)
            .Map(dest => dest.Progress, src => src.Progress.Value)
            .Map(dest => dest.Assignees, src => src.Roles
                .Where(r => r.Role == ProjectStageRole.Assignee)
                .Select(r => EmployeeNavigationDto.From(r.Employee!)));
    }
}
