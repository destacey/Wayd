using Wayd.ProjectPortfolioManagement.Application.Projects.Commands;
using Wayd.ProjectPortfolioManagement.Application.Projects.Dtos;
using TaskStatus = Wayd.ProjectPortfolioManagement.Domain.Enums.TaskStatus;

namespace Wayd.Web.Api.Models.Ppm.Projects;

/// <summary>Replaces a project stage's description, status, planned dates, progress and assignees; every field is overwritten. The stage's name comes from its lifecycle and cannot be changed.</summary>
public sealed record UpdateProjectStageRequest
{
    /// <summary>What the stage covers in this project. Required; at most 1024 characters.</summary>
    public required string Description { get; set; }

    /// <summary>The stage's status, as a task status id: 1 Not Started, 2 In Progress, 3 Completed, 4 Canceled.</summary>
    public int Status { get; set; }

    /// <summary>The stage's planned first day, as a calendar date (yyyy-MM-dd). Set together with <c>plannedEnd</c> or leave both null; the range must cover the stage's dated top-level tasks.</summary>
    public LocalDate? PlannedStart { get; set; }

    /// <summary>The stage's planned last day, as a calendar date (yyyy-MM-dd), on or after <c>plannedStart</c>. Set together with <c>plannedStart</c> or leave both null.</summary>
    public LocalDate? PlannedEnd { get; set; }

    /// <summary>The stage's percent complete, from 0 to 100.</summary>
    public decimal Progress { get; set; }

    /// <summary>Employee ids of the stage's assignees, replacing the current ones; an omitted or empty list removes every assignee, and only an explicit null leaves them unchanged.</summary>
    public List<Guid>? AssigneeIds { get; set; } = [];

    public UpdateProjectStageCommand ToCommand(Guid projectId, Guid stageId)
    {
        return new UpdateProjectStageCommand(projectId, stageId, Description, Status, PlannedStart, PlannedEnd, Progress, AssigneeIds);
    }

    public static UpdateProjectStageRequest FromDto(ProjectStageDetailsDto dto)
    {
        return new UpdateProjectStageRequest
        {
            Description = dto.Description,
            Status = dto.Status.Id,
            PlannedStart = dto.Start,
            PlannedEnd = dto.End,
            Progress = dto.Progress,
            AssigneeIds = [.. dto.Assignees.Select(a => a.Id)],
        };
    }
}

public sealed class UpdateProjectStageRequestValidator : CustomValidator<UpdateProjectStageRequest>
{
    public UpdateProjectStageRequestValidator()
    {
        RuleFor(x => x.Description)
            .NotEmpty()
            .MaximumLength(1024);

        RuleFor(x => x.Status)
            .Must(s => Enum.IsDefined(typeof(TaskStatus), s))
            .WithMessage("Invalid status value.");

        RuleFor(x => x)
            .Must(x => (x.PlannedStart == null && x.PlannedEnd == null) || (x.PlannedStart != null && x.PlannedEnd != null))
            .WithMessage("Start and End must either both be null or both have a value.");

        RuleFor(x => x)
            .Must(x => x.PlannedStart == null || x.PlannedEnd == null || x.PlannedStart <= x.PlannedEnd)
            .WithMessage("End date must be greater than or equal to start date.");

        RuleFor(x => x.Progress)
            .InclusiveBetween(0, 100);

        RuleFor(x => x.AssigneeIds)
            .Must(ids => ids == null || ids.All(id => id != Guid.Empty))
            .WithMessage("AssigneeIds cannot contain empty GUIDs.");
    }
}
