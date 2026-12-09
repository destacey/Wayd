using Wayd.Common.Application.Dtos;
using Wayd.Common.Application.Employees.Dtos;
using Wayd.ProjectPortfolioManagement.Domain.Enums;
using Wayd.ProjectPortfolioManagement.Domain.Models;

namespace Wayd.ProjectPortfolioManagement.Application.ProjectTasks.Dtos;

/// <summary>
/// Lightweight DTO for a project task in list views.
/// </summary>
public sealed record ProjectTaskListDto : IMapFrom<ProjectTask>
{
    /// <summary>The task's id.</summary>
    public Guid Id { get; set; }
    /// <summary>The task's key in the form {ProjectKey}-{Number}, such as "APOLLO-1".</summary>
    public required string Key { get; set; }
    /// <summary>The id of the project the task belongs to.</summary>
    public Guid ProjectId { get; set; }
    /// <summary>The task's name.</summary>
    public required string Name { get; set; }
    /// <summary>Whether this is a Task, with a planned date range, or a Milestone, with a single planned date.</summary>
    public required SimpleNavigationDto Type { get; set; }
    /// <summary>The task's status: Not Started, In Progress, Completed or Canceled.</summary>
    public required SimpleNavigationDto Status { get; set; }
    /// <summary>The task's priority: Low, Medium, High or Critical.</summary>
    public required SimpleNavigationDto Priority { get; set; }

    /// <summary>
    /// The assignees of the project task.
    /// </summary>
    public required List<EmployeeNavigationDto> Assignees { get; set; } = [];

    /// <summary>
    /// The progress of the task as a percentage (0 to 100).
    /// </summary>
    public decimal Progress { get; set; }
    /// <summary>The task's position among its siblings under the same parent, from which its WBS number is derived.</summary>
    public int Order { get; set; }
    /// <summary>The id of the parent task, or null for a top-level task.</summary>
    public Guid? ParentId { get; set; }
    /// <summary>The parent task, or null for a top-level task.</summary>
    public ProjectTaskNavigationDto? Parent { get; set; }
    /// <summary>The first planned day (YYYY-MM-DD) of a Task. Null for a milestone or an unscheduled task.</summary>
    public LocalDate? PlannedStart { get; set; }
    /// <summary>The last planned day (YYYY-MM-DD) of a Task, inclusive. Null for a milestone, an unscheduled task, or an open-ended range.</summary>
    public LocalDate? PlannedEnd { get; set; }
    /// <summary>The planned day (YYYY-MM-DD) of a Milestone. Always null for a Task.</summary>
    public LocalDate? PlannedDate { get; set; }
    /// <summary>The estimated effort in hours. Null when not estimated.</summary>
    public decimal? EstimatedEffortHours { get; set; }

    /// <summary>
    /// The project deliverables this task serves, by id.
    /// </summary>
    public List<Guid> DeliverableIds { get; set; } = [];

    public void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<ProjectTask, ProjectTaskListDto>()
            .Map(dest => dest.Key, src => src.Key.Value)
            .Map(dest => dest.Type, src => SimpleNavigationDto.FromEnum(src.Type))
            .Map(dest => dest.Status, src => SimpleNavigationDto.FromEnum(src.Status))
            .Map(dest => dest.Progress, src => src.Progress.Value)
            .Map(dest => dest.DeliverableIds, src => src.DeliverableLinks.Select(l => l.ProjectDeliverableId).ToList())
            .Map(dest => dest.Assignees, src => src.Roles.Where(r => r.Role == TaskRole.Assignee).Select(r => EmployeeNavigationDto.From(r.Employee!)).ToList())
            .Map(dest => dest.Priority, src => SimpleNavigationDto.FromEnum(src.Priority))
            .Map(dest => dest.PlannedStart, src => src.PlannedDateRange != null ? src.PlannedDateRange.Start : (LocalDate?)null)
            .Map(dest => dest.PlannedEnd, src => src.PlannedDateRange != null ? src.PlannedDateRange.End : null);
    }
}
