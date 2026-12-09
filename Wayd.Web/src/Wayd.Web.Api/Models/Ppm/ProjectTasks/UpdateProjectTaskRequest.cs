using Microsoft.AspNetCore.JsonPatch.SystemTextJson;
using Wayd.ProjectPortfolioManagement.Application.ProjectTasks.Commands;
using Wayd.ProjectPortfolioManagement.Application.ProjectTasks.Dtos;
using Wayd.ProjectPortfolioManagement.Domain.Enums;
using TaskStatus = Wayd.ProjectPortfolioManagement.Domain.Enums.TaskStatus;

namespace Wayd.Web.Api.Models.Ppm.ProjectTasks;

/// <summary>Replaces a project task's details. Every field is overwritten except <c>assigneeIds</c> and <c>deliverableIds</c>, which are left as they are when null; for a partial change, use the JSON Patch endpoint.</summary>
public sealed record UpdateProjectTaskRequest
{
    /// <summary>
    /// The ID of the task.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// The name of the task.
    /// </summary>
    public string Name { get; set; } = default!;

    /// <summary>
    /// A detailed description of the task (optional).
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// The task's status: 1 Not Started, 2 In Progress, 3 Completed, 4 Canceled. A milestone cannot be In Progress.
    /// </summary>
    public int StatusId { get; set; }

    /// <summary>
    /// The task's priority: 1 Low, 2 Medium, 3 High.
    /// </summary>
    public int PriorityId { get; set; }

    /// <summary>
    /// The assignees of the project task, by employee id, replacing its assignees. Null leaves them as they are; an
    /// empty list removes every assignee.
    /// </summary>
    public List<Guid>? AssigneeIds { get; set; }

    /// <summary>
    /// The task's percent complete, 0 to 100 (optional). A milestone takes its progress from its status instead.
    /// </summary>
    public decimal? Progress { get; set; }

    /// <summary>
    /// The ID of the parent stage or task. A different one moves the task, which is refused when its dependencies
    /// would then form a loop or link a task to its own summary task or subtask.
    /// </summary>
    public Guid ParentId { get; set; }

    /// <summary>
    /// The planned start date for the task.
    /// </summary>
    public LocalDate? PlannedStart { get; set; }

    /// <summary>
    /// The planned end date for the task.
    /// </summary>
    public LocalDate? PlannedEnd { get; set; }

    /// <summary>
    /// The planned date for a milestone.
    /// </summary>
    public LocalDate? PlannedDate { get; set; }

    /// <summary>
    /// The estimated effort in hours (optional).
    /// </summary>
    public decimal? EstimatedEffortHours { get; set; }

    /// <summary>
    /// The deliverables of the same project the task serves, by id, replacing its links. Null leaves its links as
    /// they are; an empty list unlinks it from every deliverable.
    /// </summary>
    public List<Guid>? DeliverableIds { get; set; }

    /// <summary>
    /// The update that would leave the task exactly as it is: the record a JSON Patch is applied to.
    /// </summary>
    public static UpdateProjectTaskRequest FromDto(ProjectTaskDto dto)
    {
        return new UpdateProjectTaskRequest
        {
            Id = dto.Id,
            Name = dto.Name,
            Description = dto.Description,
            StatusId = dto.Status.Id,
            PriorityId = dto.Priority.Id,
            Progress = dto.Progress,
            ParentId = dto.ParentId ?? dto.ProjectStageId,
            PlannedStart = dto.PlannedStart,
            PlannedEnd = dto.PlannedEnd,
            PlannedDate = dto.PlannedDate,
            EstimatedEffortHours = dto.EstimatedEffortHours,
            AssigneeIds = [.. dto.Assignees.Select(a => a.Id)],
            DeliverableIds = [.. dto.DeliverableIds]
        };
    }

    /// <summary>
    /// The update a task patch sends once applied. A patch that does not name the deliverables leaves the task's
    /// links alone, rather than writing back the ones read before it: another change may have linked the task since.
    /// </summary>
    public static UpdateProjectTaskRequest AfterPatch(
        UpdateProjectTaskRequest patched, JsonPatchDocument<UpdateProjectTaskRequest> patchDocument)
    {
        var namesDeliverables = patchDocument.Operations.Any(o =>
            NamesDeliverables(o.path) || NamesDeliverables(o.from));

        return namesDeliverables ? patched : patched with { DeliverableIds = null };
    }

    private static bool NamesDeliverables(string? path) =>
        path is not null
        && (path.Equals("/deliverableIds", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("/deliverableIds/", StringComparison.OrdinalIgnoreCase));

    public UpdateProjectTaskCommand ToUpdateProjectTaskCommand()
    {
        var plannedDateRange = PlannedStart is null || PlannedEnd is null
            ? null
            : new FlexibleDateRange((LocalDate)PlannedStart, (LocalDate)PlannedEnd);

        return new UpdateProjectTaskCommand(
            Id,
            Name,
            Description,
            (TaskStatus)StatusId,
            (TaskPriority)PriorityId,
            Progress.HasValue ? new Progress(Progress.Value) : null,
            ParentId,
            plannedDateRange,
            PlannedDate,
            EstimatedEffortHours,
            AssigneeIds,
            DeliverableIds
        );
    }
}

public sealed class UpdateProjectTaskRequestValidator : CustomValidator<UpdateProjectTaskRequest>
{
    public UpdateProjectTaskRequestValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty();

        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(128);

        RuleFor(x => x.Description)
            .MaximumLength(2048);

        RuleFor(x => x.StatusId)
            .Must(status => Enum.IsDefined(typeof(TaskStatus), status))
            .WithMessage("Invalid task status.");

        RuleFor(x => x.PriorityId)
            .Must(priority => Enum.IsDefined(typeof(TaskPriority), priority))
            .WithMessage("Invalid task priority.");

        RuleFor(x => x.AssigneeIds)
            .Must(ids => ids == null || ids.All(id => id != Guid.Empty))
            .WithMessage("AssigneeIds cannot contain empty GUIDs.");

        RuleFor(x => x.DeliverableIds)
            .Must(ids => ids == null || ids.All(id => id != Guid.Empty))
            .WithMessage("DeliverableIds cannot contain empty GUIDs.");

        RuleFor(x => x.PlannedStart)
            .Must((request, plannedStart) => (request.PlannedStart == null && request.PlannedEnd == null) || (request.PlannedStart != null && request.PlannedEnd != null))
            .WithMessage("PlannedStart and PlannedEnd must either both be null or both have a value.");

        RuleFor(x => x.PlannedEnd)
            .Must((request, plannedEnd) => request.PlannedStart == null || request.PlannedEnd == null || request.PlannedStart <= request.PlannedEnd)
            .WithMessage("PlannedEnd must be greater than or equal to PlannedStart.");

        RuleFor(x => x.EstimatedEffortHours)
            .GreaterThan(0);
    }
}
