using Wayd.Common.Application.Dtos;
using Wayd.ProjectPortfolioManagement.Domain.Models;

namespace Wayd.ProjectPortfolioManagement.Application.Projects.Dtos;

/// <summary>A project's current health check, as a project's details carry it.</summary>
public sealed record ProjectHealthCheckDto : IMapFrom<ProjectHealthCheck>
{
    /// <summary>The health check's id.</summary>
    public Guid Id { get; set; }
    /// <summary>The reported health: Healthy, At Risk or Unhealthy.</summary>
    public required SimpleNavigationDto Status { get; set; }
    /// <summary>The employee who reported the health check.</summary>
    public required NavigationDto ReportedBy { get; set; }
    /// <summary>When the health check was reported.</summary>
    public Instant ReportedOn { get; set; }
    /// <summary>When the health check stops being current; after it, the project has no current health until another is reported.</summary>
    public Instant Expiration { get; set; }
    /// <summary>The reporter's explanation of the health. Null when none was given.</summary>
    public string? Note { get; set; }

    public void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<ProjectHealthCheck, ProjectHealthCheckDto>()
            .Map(dest => dest.Status, src => SimpleNavigationDto.FromEnum(src.Status))
            .Map(dest => dest.ReportedBy, src => NavigationDto.Create(src.ReportedBy.Id, src.ReportedBy.Key, src.ReportedBy.Name.DisplayName));
    }
}
