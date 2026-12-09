using CsvHelper;
using Wayd.Common.Extensions;
using Wayd.Common.Domain.Extensions.ProjectPortfolioManagement;
using Wayd.Common.Domain.Models.ProjectPortfolioManagement;
using Wayd.ProjectPortfolioManagement.Application.ProjectTasks.Dtos;
using Wayd.ProjectPortfolioManagement.Domain.Enums;
using TaskStatus = Wayd.ProjectPortfolioManagement.Domain.Enums.TaskStatus;

namespace Wayd.Web.Api.Models.Ppm.ProjectTasks;

/// <summary>
/// A single CSV row for the project task import. The project is referenced by key and the stage by name
/// (stages come from the project's assigned lifecycle). A task nests under another row in this file by its
/// <c>ParentImportId</c>, or under a task the project already has by <c>ParentTaskId</c>;
/// with neither it is a root task of its stage. Rows may be listed in any order — parents are applied
/// before children.
/// </summary>
[CsvRecord]
public sealed partial class ImportProjectTaskRequest
{
    /// <summary>
    /// The caller's own key for this row, unique within the file (case-insensitively). Results are
    /// reported against it, and child rows name it as their ParentImportId. Leave a cell blank and the
    /// row is known by its position instead, but the column itself must be in the file.
    /// </summary>
    public string? ImportId { get; set; }

    /// <summary>The project this task belongs to, by key.</summary>
    public string ProjectKey { get; set; } = default!;

    /// <summary>The task's name. Required; at most 128 characters.</summary>
    public string Name { get; set; } = default!;

    /// <summary>What the task involves; at most 2048 characters.</summary>
    public string? Description { get; set; }

    /// <summary>A stage of the project's assigned lifecycle, by name.</summary>
    public string StageName { get; set; } = default!;

    /// <summary>The ImportId of the row this task nests under. Empty makes it a root task of its stage.</summary>
    public string? ParentImportId { get; set; }

    /// <summary>The id of an existing task this one nests under. Cannot be combined with ParentImportId.</summary>
    public Guid? ParentTaskId { get; set; }

    /// <summary>'Task' or 'Milestone'.</summary>
    [CsvValues(typeof(ProjectTaskType))]
    public string Type { get; set; } = nameof(ProjectTaskType.Task);

    /// <summary>The task's status (case-insensitive): NotStarted, InProgress, Completed or Canceled; defaults to NotStarted. A milestone cannot be InProgress.</summary>
    [CsvValues(typeof(TaskStatus))]
    public string Status { get; set; } = nameof(TaskStatus.NotStarted);

    /// <summary>The task's priority (case-insensitive): Low, Medium or High; defaults to Medium.</summary>
    [CsvValues(typeof(TaskPriority))]
    public string Priority { get; set; } = nameof(TaskPriority.Medium);

    /// <summary>Percent complete (0-100). Required for tasks, not allowed for milestones.</summary>
    public decimal? Progress { get; set; }

    /// <summary>Planned start, for tasks. Milestones use PlannedDate instead.</summary>
    public DateOnly? PlannedStart { get; set; }

    /// <summary>Planned end, for tasks. On or after PlannedStart.</summary>
    public DateOnly? PlannedEnd { get; set; }

    /// <summary>The milestone's date. Only for milestones.</summary>
    public DateOnly? PlannedDate { get; set; }

    /// <summary>Estimated effort in hours. Greater than 0 when present.</summary>
    public decimal? EstimatedEffortHours { get; set; }

    /// <summary>Semicolon-separated employee numbers assigned to the task.</summary>
    public string? Assignees { get; set; }

    /// <summary>Semicolon-separated ids of the deliverables of the same project the task serves.</summary>
    public string? DeliverableIds { get; set; }

    public ImportProjectTaskDto ToImportProjectTaskDto()
    {
        var type = Enum.Parse<ProjectTaskType>(Type.Trim(), ignoreCase: true);
        var status = Enum.Parse<TaskStatus>(Status.Trim(), ignoreCase: true);
        var priority = Enum.Parse<TaskPriority>(Priority.Trim(), ignoreCase: true);

        return new ImportProjectTaskDto(
            new ProjectKey(ProjectKey),
            Name,
            Description,
            type,
            status,
            priority,
            StageName,
            string.IsNullOrWhiteSpace(ParentImportId) ? null : ParentImportId,
            ParentTaskId,
            Progress,
            PlannedStart?.ToLocalDate(),
            PlannedEnd?.ToLocalDate(),
            PlannedDate?.ToLocalDate(),
            EstimatedEffortHours,
            CsvList.Split(Assignees),
            CsvList.SplitIds(DeliverableIds));
    }
}

public sealed class ImportProjectTaskRequestValidator : CustomValidator<ImportProjectTaskRequest>
{
    public ImportProjectTaskRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(t => t.ProjectKey)
            .NotEmpty()
            .Must(k => k.Trim().IsValidProjectKeyFormat())
                .WithMessage("Invalid project key format. Project keys are uppercase letters and numbers only, 2-20 characters.");

        RuleFor(t => t.Name)
            .NotEmpty()
            .MaximumLength(128);

        RuleFor(t => t.Description)
            .MaximumLength(2048);

        RuleFor(t => t.StageName)
            .NotEmpty();

        RuleFor(t => t)
            .Must(t => string.IsNullOrWhiteSpace(t.ParentImportId) || t.ParentTaskId is null)
                .WithMessage("A task cannot name both a ParentImportId and a ParentTaskId.");

        RuleFor(t => t.Type)
            .NotEmpty()
            .Must(t => Enum.TryParse<ProjectTaskType>(t.Trim(), ignoreCase: true, out _))
                .WithMessage("Type must be either 'Task' or 'Milestone'.");

        RuleFor(t => t.Status)
            .NotEmpty()
            .Must(s => Enum.TryParse<TaskStatus>(s.Trim(), ignoreCase: true, out _))
                .WithMessage("Status is not a valid task status.");

        RuleFor(t => t.Priority)
            .NotEmpty()
            .Must(p => Enum.TryParse<TaskPriority>(p.Trim(), ignoreCase: true, out _))
                .WithMessage("Priority is not a valid task priority.");

        RuleFor(t => t.Progress)
            .InclusiveBetween(0m, 100m);

        RuleFor(t => t.EstimatedEffortHours)
            .GreaterThan(0);

        RuleFor(t => t.PlannedEnd)
            .Must((t, end) => end is null || t.PlannedStart is null || t.PlannedStart <= end)
                .WithMessage("PlannedEnd must be on or after PlannedStart.");

        RuleFor(t => t.DeliverableIds)
            .Must(CsvList.AreAllIds)
                .WithMessage("DeliverableIds must be deliverable ids separated by semicolons.");
    }
}
