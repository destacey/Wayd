using Wayd.Common.Application.Dtos;
using Wayd.ProjectPortfolioManagement.Domain.Models;

namespace Wayd.ProjectPortfolioManagement.Application.Projects.Dtos;

/// <summary>A project stage, a phase of the project created from its lifecycle, as a list row.</summary>
public sealed record ProjectStageListDto : IMapFrom<ProjectStage>
{
    /// <summary>The project stage's id.</summary>
    public Guid Id { get; set; }
    /// <summary>The stage's name, copied from the project's lifecycle and not editable.</summary>
    public required string Name { get; set; }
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

    public static void RegisterMapping(TypeAdapterConfig config)
    {
        config.NewConfig<ProjectStage, ProjectStageListDto>()
            .Map(dest => dest.Status, src => SimpleNavigationDto.FromEnum(src.Status))
            .Map(dest => dest.Start, src => src.DateRange != null ? src.DateRange.Start : (LocalDate?)null)
            .Map(dest => dest.End, src => src.DateRange != null ? src.DateRange.End : (LocalDate?)null)
            .Map(dest => dest.Progress, src => src.Progress.Value);
    }

    public void ConfigureMapping(TypeAdapterConfig config)
    {
        RegisterMapping(config);
    }
}
