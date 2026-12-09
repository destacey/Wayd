using Wayd.Common.Application.Dtos;
using Wayd.Common.Application.Employees.Dtos;
using Wayd.Work.Application.WorkItems.Dtos;

namespace Wayd.Work.Application.WorkItemDependencies.Dtos;

/// <summary>
/// A dependency seen from one work item: the work item at the other end and whether it is that item's
/// predecessor or successor. Returned when listing a work item's dependencies.
/// </summary>
public sealed record ScopedDependencyDto
{
    /// <summary>The dependency's id.</summary>
    public Guid Id { get; set; }

    /// <summary>The work item at the other end of the dependency.</summary>
    public required WorkItemDetailsNavigationDto Dependency { get; set; }

    /// <summary>
    /// What <c>dependency</c> is to the work item the list was asked for: Predecessor (it depends on that item) or
    /// Successor (that item depends on it).
    /// </summary>
    public required string Type { get; set; }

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
    public required SimpleNavigationDto Scope { get; set; }

    /// <summary>When the dependency link was created.</summary>
    public Instant CreatedOn { get; set; }

    /// <summary>The employee who created the link; null when unknown or not linked to an employee.</summary>
    public EmployeeNavigationDto? CreatedBy { get; set; }

    /// <summary>The comment left on the link; null when there is none.</summary>
    public string? Comment { get; set; }

    /// <summary>
    /// Converts a work item dependency to a scoped dependency.
    /// </summary>
    /// <param name="link"></param>
    /// <param name="workItemKey">The work item key in which the dependencies are scoped to.</param>
    /// <returns></returns>
    public static ScopedDependencyDto From(DependencyDto link, WorkItemKey workItemKey)
    {
        ArgumentNullException.ThrowIfNull(link);
        ArgumentNullException.ThrowIfNull(workItemKey);
        ArgumentNullException.ThrowIfNull(link.Source);
        ArgumentNullException.ThrowIfNull(link.Target);

        var isOutbound = link.Source.Key == workItemKey;

        return new ScopedDependencyDto
        {
            Id = link.Id,
            Dependency = isOutbound ? link.Target : link.Source,
            Type = isOutbound ? "Successor" : "Predecessor",
            State = link.State,
            Health = link.Health,
            Scope = link.Scope,
            CreatedOn = link.CreatedOn,
            CreatedBy = link.CreatedBy,
            Comment = link.Comment
        };
    }
}
