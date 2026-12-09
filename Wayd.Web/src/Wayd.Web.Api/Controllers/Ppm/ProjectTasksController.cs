using Microsoft.AspNetCore.JsonPatch.SystemTextJson;
using Wayd.Common.Domain.Models.ProjectPortfolioManagement;
using Wayd.ProjectPortfolioManagement.Application.Projects.Queries;
using Wayd.ProjectPortfolioManagement.Application.ProjectTasks.Commands;
using Wayd.ProjectPortfolioManagement.Application.ProjectTasks.Dtos;
using Wayd.ProjectPortfolioManagement.Application.ProjectTasks.Models;
using Wayd.ProjectPortfolioManagement.Application.ProjectTasks.Queries;
using Wayd.Web.Api.Extensions;
using Wayd.Web.Api.Models.Ppm.ProjectTasks;
using TaskStatus = Wayd.ProjectPortfolioManagement.Domain.Enums.TaskStatus;

namespace Wayd.Web.Api.Controllers.Ppm;

[Route("api/ppm/projects/{projectIdOrKey}/tasks")]
[ApiController]
[McpTools(McpToolset.Ppm, "wayd-ppm")]
public class ProjectTasksController(ILogger<ProjectTasksController> logger, IDispatcher dispatcher) : ControllerBase
{
    private readonly ILogger<ProjectTasksController> _logger = logger;
    private readonly IDispatcher _dispatcher = dispatcher;

    [HttpGet]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.Projects)]
    [EndpointSummary("Get a list of project tasks.")]
    [McpTool("Tasks_GetProjectTasks", "List project tasks")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IEnumerable<ProjectTaskListDto>>> GetProjectTasks(
        string projectIdOrKey,
        CancellationToken cancellationToken,
        [FromQuery] TaskStatus? status = null,
        [FromQuery] Guid? parentId = null)
    {
        var tasks = await _dispatcher.Send(
            new GetProjectTasksQuery(projectIdOrKey, status, parentId),
            cancellationToken);

        return Ok(tasks);
    }

    [HttpGet("{taskIdOrKey}")]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.Projects)]
    [EndpointSummary("Get project task details.")]
    [McpTool("Tasks_GetProjectTask", "Get project task")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProjectTaskDto>> GetProjectTask(
        string projectIdOrKey,
        string taskIdOrKey,
        CancellationToken cancellationToken)
    {
        var task = await _dispatcher.Send(new GetProjectTaskQuery(taskIdOrKey), cancellationToken);

        return task is not null
            ? Ok(task)
            : NotFound();
    }

    [HttpPost]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.Projects)]
    [EndpointSummary("Create a project task.")]
    [McpTool("Tasks_CreateProjectTask", "Create a project task", Destructive = false)]
    [ProducesResponseType(typeof(ProjectTaskIdAndKey), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<ProjectTaskIdAndKey>> CreateProjectTask(
        string projectIdOrKey,
        [FromBody] CreateProjectTaskRequest request,
        CancellationToken cancellationToken)
    {
        var projectId = await ResolveProjectId(projectIdOrKey, cancellationToken);
        if (projectId is null)
            return NotFound($"Project with identifier '{projectIdOrKey}' not found.");

        var result = await _dispatcher.Send(request.ToCreateProjectTaskCommand(projectId.Value), cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(
                nameof(GetProjectTask),
                new { projectIdOrKey, taskIdOrKey = result.Value.Key },
                result.Value)
            : BadRequest(result.ToBadRequestObject(HttpContext));
    }

    [HttpPut("{id}")]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.Projects)]
    [EndpointSummary("Update a project task.")]
    [EndpointDescription("For a partial change, use Tasks_PatchProjectTask instead.")]
    [McpTool("Tasks_UpdateProjectTask", "Update a project task")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult> UpdateProjectTask(
        string projectIdOrKey,
        Guid id,
        [FromBody] UpdateProjectTaskRequest request,
        CancellationToken cancellationToken)
    {
        if (id != request.Id)
            return BadRequest(ProblemDetailsExtensions.ForRouteParamMismatch(HttpContext));

        var result = await _dispatcher.Send(request.ToUpdateProjectTaskCommand(), cancellationToken);

        return result.IsSuccess
            ? NoContent()
            : BadRequest(result.ToBadRequestObject(HttpContext));
    }

    [HttpPatch("{id}")]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.Projects)]
    [EndpointSummary("Partially update a project task using JSON Patch (RFC 6902).")]
    [EndpointDescription(
        "Prefer this to Tasks_UpdateProjectTask for any partial change. Paths are the update's camelCase fields: /name, /description, /statusId and /priorityId (ids from Tasks_GetTaskStatuses and Tasks_GetTaskPriorities), /assigneeIds, /progress, /parentId (a parent task, or the stage for a top-level task), /plannedStart and /plannedEnd (set both, or clear both), /plannedDate, /estimatedEffortHours, /deliverableIds (deliverables of the same project, from Projects_GetDeliverables). `replace` changes a field; `add` with `/assigneeIds/-` or `/deliverableIds/-` appends one id to a list; to remove from a list, `replace` the whole list with the set that should remain — never remove by index. A field the patch does not name keeps its value. Assignee ids are employee ids. Confirm with the user before calling.")]
    [McpTool("Tasks_PatchProjectTask", "Patch a project task")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public Task<ActionResult> PatchProjectTask(
        string projectIdOrKey,
        Guid id,
        [FromBody] JsonPatchDocument<UpdateProjectTaskRequest> patchDocument,
        CancellationToken cancellationToken)
        => this.Patch(
            patchDocument,
            async ct =>
            {
                // The command is keyed on the task alone, so a task outside the routed project must read as missing.
                var projectId = await ResolveProjectId(projectIdOrKey, ct);
                var task = await _dispatcher.Send(new GetProjectTaskQuery(id.ToString()), ct);
                return task is not null && task.ProjectId == projectId ? task : null;
            },
            $"Project task with ID '{id}' not found.",
            UpdateProjectTaskRequest.FromDto,
            (request, ct) => _dispatcher.Send(
                UpdateProjectTaskRequest.AfterPatch(request with { Id = id }, patchDocument).ToUpdateProjectTaskCommand(), ct),
            cancellationToken);

    [HttpDelete("{id}")]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.Projects)]
    [EndpointSummary("Delete a project task.")]
    [McpTool("Tasks_DeleteProjectTask", "Delete a project task")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> DeleteProjectTask(
        string projectIdOrKey,
        Guid id,
        CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(new DeleteProjectTaskCommand(id), cancellationToken);

        return result.IsSuccess
            ? NoContent()
            : BadRequest(result.ToBadRequestObject(HttpContext));
    }

    [HttpPut("{id}/placement")]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.Projects)]
    [EndpointSummary("Update a project task's placement within a parent.")]
    [EndpointDescription(
        "Moves a task, with its subtasks, to another place in the plan or reorders it among its siblings; nothing else about the task changes. `parentId` is a stage id (the task becomes a top-level task in that stage) or another task's id (it becomes that task's child); a milestone cannot be a parent, and a task cannot move under itself or its own subtasks; a move is refused when the task's dependencies, with those of the summary tasks it would sit under, would then form a loop or link a task to its own summary task or subtask. `order` is the 1-based position among the new parent's children; omit it to place the task last. Moving to another stage moves its subtasks too. `taskId` in the body must match the id path parameter, which takes the task's UUID only; the project accepts a UUID or key. Confirm with the user before calling.")]
    [McpTool("Tasks_UpdateProjectTaskPlacement", "Move a project task")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult> UpdateProjectTaskPlacement(
        string projectIdOrKey,
        Guid id,
        [FromBody] UpdateProjectTaskPlacementRequest request,
        CancellationToken cancellationToken)
    {
        if (id != request.TaskId)
            return BadRequest(ProblemDetailsExtensions.ForRouteParamMismatch(HttpContext));

        var projectId = await ResolveProjectId(projectIdOrKey, cancellationToken);
        if (projectId is null)
            return NotFound($"Project with identifier '{projectIdOrKey}' not found.");

        var result = await _dispatcher.Send(request.ToUpdateProjectTaskPlacementCommand(projectId.Value), cancellationToken);

        return result.IsSuccess
            ? NoContent()
            : BadRequest(result.ToBadRequestObject(HttpContext));
    }

    [HttpGet("critical-path")]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.Projects)]
    [EndpointSummary("Get the critical path for the project.")]
    [EndpointDescription("Returns the IDs of the tasks on the critical path, earliest first: the tasks with no slack, which cannot slip a day without moving the plan's finish. Calculated over dated tasks and milestones with their finish-to-start dependencies, in calendar days: any gap between a task and its successor, a weekend included, is slack. A dependency on a summary task applies to the tasks beneath it. An undated or open-ended task carries its predecessors' finish through to its successors but is never returned. Canceled tasks are left out, as are tasks in or after a dependency loop already in the plan (Projects_GetHealthCheckEvidence lists those). Empty when the project is not found or has no dated tasks.")]
    [McpTool("Tasks_GetCriticalPath", "Get project critical path")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IEnumerable<Guid>>> GetCriticalPath(
        string projectIdOrKey,
        CancellationToken cancellationToken)
    {
        var criticalPath = await _dispatcher.Send(new GetCriticalPathQuery(projectIdOrKey), cancellationToken);

        return Ok(criticalPath.TaskIds);
    }

    [HttpPost("{id}/dependencies")]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.Projects)]
    [EndpointSummary("Add a dependency to a task.")]
    [EndpointDescription("Creates a finish-to-start dependency where the specified task is the predecessor. A dependency on a summary task applies to every task beneath it. Refused when it would close a loop, including through a summary task's dependencies, or join a task to its own summary task or subtask.")]
    [McpTool("Tasks_AddTaskDependency", "Add a task dependency", Destructive = false)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult> AddTaskDependency(
        string projectIdOrKey,
        Guid id,
        [FromBody] AddTaskDependencyRequest request,
        CancellationToken cancellationToken)
    {
        if (id != request.PredecessorId)
            return BadRequest(ProblemDetailsExtensions.ForRouteParamMismatch(HttpContext));

        var projectId = await ResolveProjectId(projectIdOrKey, cancellationToken);
        if (projectId is null)
            return NotFound($"Project with identifier '{projectIdOrKey}' not found.");

        var result = await _dispatcher.Send(new AddProjectTaskDependencyCommand(projectId.Value, request.PredecessorId, request.SuccessorId), cancellationToken);

        return result.IsSuccess
            ? NoContent()
            : BadRequest(result.ToBadRequestObject(HttpContext));
    }

    [HttpDelete("{id}/dependencies/{successorId}")]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.Projects)]
    [EndpointSummary("Remove a dependency from a task.")]
    [EndpointDescription("Removes the finish-to-start dependency between the predecessor and successor tasks.")]
    [McpTool("Tasks_RemoveTaskDependency", "Remove a task dependency")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult> RemoveTaskDependency(
        string projectIdOrKey,
        Guid id,
        Guid successorId,
        CancellationToken cancellationToken)
    {

        var projectId = await ResolveProjectId(projectIdOrKey, cancellationToken);
        if (projectId is null)
            return NotFound($"Project with identifier '{projectIdOrKey}' not found.");

        var result = await _dispatcher.Send(new RemoveProjectTaskDependencyCommand(projectId.Value, id, successorId), cancellationToken);

        return result.IsSuccess
            ? NoContent()
            : BadRequest(result.ToBadRequestObject(HttpContext));
    }

    [HttpGet("/api/ppm/projects/tasks/types")]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.Projects)]
    [EndpointSummary("Get a list of all task types.")]
    [McpTool("Tasks_GetTaskTypes", "List task types")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IEnumerable<ProjectTaskTypeDto>>> GetTaskTypes(CancellationToken cancellationToken)
    {
        var items = await _dispatcher.Send(new GetProjectTaskTypesQuery(), cancellationToken);
        return Ok(items.OrderBy(c => c.Order));
    }

    [HttpGet("/api/ppm/projects/tasks/statuses")]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.Projects)]
    [EndpointSummary("Get a list of all task statuses.")]
    [McpTool("Tasks_GetTaskStatuses", "List task statuses")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IEnumerable<TaskStatusDto>>> GetTaskStatuses(CancellationToken cancellationToken)
    {
        var items = await _dispatcher.Send(new GetProjectTaskStatusesQuery(), cancellationToken);
        return Ok(items.OrderBy(c => c.Order));
    }

    [HttpGet("/api/ppm/projects/tasks/priorities")]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.Projects)]
    [EndpointSummary("Get a list of all task priorities.")]
    [McpTool("Tasks_GetTaskPriorities", "List task priorities")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IEnumerable<TaskPriorityDto>>> GetTaskPriorities(CancellationToken cancellationToken)
    {
        var items = await _dispatcher.Send(new GetProjectTaskPrioritiesQuery(), cancellationToken);
        return Ok(items.OrderBy(c => c.Order));
    }

    private async Task<Guid?> ResolveProjectId(string projectIdOrKey, CancellationToken cancellationToken)
    {
        if (Guid.TryParse(projectIdOrKey, out var id))
        {
            return id;
        }

        try
        {
            var key = new ProjectKey(projectIdOrKey);
            return await _dispatcher.Send(new GetProjectIdQuery(key), cancellationToken);
        }
        catch
        {
            return null;
        }
    }
}
