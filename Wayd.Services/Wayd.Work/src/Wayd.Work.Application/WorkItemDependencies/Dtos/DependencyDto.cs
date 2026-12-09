using Wayd.Common.Application.Dtos;
using Wayd.Common.Application.Employees.Dtos;
using Wayd.Common.Domain.Enums.Work;
using Wayd.Work.Application.WorkItems.Dtos;

namespace Wayd.Work.Application.WorkItemDependencies.Dtos;

/// <summary>
/// A predecessor/successor dependency between two work items: the <c>target</c> needs the <c>source</c>.
/// </summary>
public sealed record DependencyDto : IMapFrom<WorkItemDependency>
{
    /// <summary>The dependency's id.</summary>
    public Guid Id { get; set; }

    /// <summary>The predecessor: the work item the other one depends on.</summary>
    public required WorkItemDetailsNavigationDto Source { get; set; }

    /// <summary>The successor: the work item that depends on the other one.</summary>
    public required WorkItemDetailsNavigationDto Target { get; set; }

    /// <summary>The kind of link, always Dependency.</summary>
    public required SimpleNavigationDto LinkType { get; set; }

    /// <summary>
    /// How far the dependency has been delivered, following the predecessor's status category: To Do, In Progress,
    /// Done or Removed; Deleted once the link itself was removed.
    /// </summary>
    public required SimpleNavigationDto State { get; set; }

    /// <summary>
    /// Whether the predecessor is planned to finish in time for the successor, comparing each end's planned dates
    /// and status: Healthy, At Risk, Unhealthy, Unknown or Closed.
    /// </summary>
    public required SimpleNavigationDto Health { get; set; }

    /// <summary>
    /// Intra-Team when both work items belong to the same team, Cross-Team when they belong to different teams,
    /// Unknown when either has no team.
    /// </summary>
    public SimpleNavigationDto Scope =>
        Source.Team != null && Target.Team != null
        ? Source.Team.Id == Target.Team.Id
            ? SimpleNavigationDto.FromEnum(DependencyScope.IntraTeam)
            : SimpleNavigationDto.FromEnum(DependencyScope.CrossTeam)
        : SimpleNavigationDto.FromEnum(DependencyScope.Unknown);

    /// <summary>When the dependency link was created.</summary>
    public Instant CreatedOn { get; set; }

    /// <summary>The employee who created the link; null when unknown or not linked to an employee.</summary>
    public EmployeeNavigationDto? CreatedBy { get; set; }

    /// <summary>The comment left on the link; null when there is none.</summary>
    public string? Comment { get; set; }

    public void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<WorkItemDependency, DependencyDto>()
            .Map(dest => dest.LinkType, src => SimpleNavigationDto.FromEnum(src.LinkType))
            .Map(dest => dest.State, src => SimpleNavigationDto.FromEnum(src.State))
            .Map(dest => dest.Health, src => SimpleNavigationDto.FromEnum(src.Health))
            .Map(dest => dest.CreatedBy, src => src.CreatedBy == null ? null : EmployeeNavigationDto.From(src.CreatedBy));
    }
}
