using Wayd.Common.Application.Dtos;
using Wayd.Common.Application.Employees.Dtos;

namespace Wayd.ProjectPortfolioManagement.Application.Projects.Dtos;

/// <summary>
/// Unified DTO for the project plan tree that includes both stages and tasks as nodes.
/// </summary>
public sealed record ProjectPlanNodeDto
{
    /// <summary>The id of the stage or task this node represents.</summary>
    public Guid Id { get; set; }

    /// <summary>
    /// The type of node: "Stage" or "Task".
    /// </summary>
    public required string NodeType { get; set; }

    /// <summary>The stage or task name.</summary>
    public required string Name { get; set; }
    /// <summary>The stage or task status: Not Started, In Progress, Completed or Canceled.</summary>
    public required SimpleNavigationDto Status { get; set; }
    /// <summary>The node's position among its siblings: a stage's order within the project, or a task's within its parent.</summary>
    public int Order { get; set; }

    /// <summary>
    /// The Work Breakdown Structure code (e.g., "1" for stages, "1.1.2" for tasks).
    /// </summary>
    public required string Wbs { get; set; }

    /// <summary>The first planned day (YYYY-MM-DD) of the stage or task. Null when unscheduled, and always null for a milestone (see <c>plannedDate</c>).</summary>
    public LocalDate? Start { get; set; }
    /// <summary>The last planned day (YYYY-MM-DD), inclusive. Null when unscheduled or open-ended, and always null for a milestone.</summary>
    public LocalDate? End { get; set; }
    /// <summary>Progress as a percentage, 0 to 100.</summary>
    public decimal Progress { get; set; }
    /// <summary>The employees assigned to the stage or task.</summary>
    public List<EmployeeNavigationDto> Assignees { get; set; } = [];

    /// <summary>
    /// The child nodes (tasks under a stage, or sub-tasks under a task).
    /// </summary>
    public List<ProjectPlanNodeDto> Children { get; set; } = [];

    // ---- Task-only fields (null/empty for stage nodes) ----

    /// <summary>
    /// The task key (e.g., "PROJ-123"). Null for stage nodes.
    /// </summary>
    public string? Key { get; set; }

    /// <summary>
    /// The task type (Task or Milestone). Null for stage nodes.
    /// </summary>
    public SimpleNavigationDto? Type { get; set; }

    /// <summary>
    /// The task priority. Null for stage nodes.
    /// </summary>
    public SimpleNavigationDto? Priority { get; set; }

    /// <summary>
    /// The parent task ID. Null for root tasks and stage nodes.
    /// </summary>
    public Guid? ParentId { get; set; }

    /// <summary>
    /// The stage ID this task belongs to. Null for stage nodes.
    /// </summary>
    public Guid? ProjectStageId { get; set; }

    /// <summary>
    /// The milestone planned date. Null for non-milestone tasks and stage nodes.
    /// </summary>
    public LocalDate? PlannedDate { get; set; }

    /// <summary>
    /// The estimated effort in hours. Null for stage nodes.
    /// </summary>
    public decimal? EstimatedEffortHours { get; set; }

    /// <summary>
    /// The project deliverables this task serves, by id. Empty for stage nodes.
    /// </summary>
    public List<Guid> DeliverableIds { get; set; } = [];
}
