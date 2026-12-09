using CsvHelper;
using Wayd.Planning.Application.PlanningIntervals.Dtos;
using Wayd.Common.Extensions;
using Wayd.Common.Domain.Enums.Planning;

namespace Wayd.Web.Api.Models.Planning.PlanningIntervals;

/// <summary>
/// A single CSV row for the planning interval objective import: one row is one team objective.
/// </summary>
[CsvRecord]
public partial class ImportPlanningIntervalObjectivesRequest
{
    /// <summary>
    /// The caller's own key for this row, unique within the file (case-insensitively). Results are
    /// reported against it. Leave a cell blank and the row is known by its position instead, but the
    /// column itself must be in the file.
    /// </summary>
    public string? ImportId { get; set; }

    /// <summary>The planning interval the objective belongs to, by id. Rows may name different intervals.</summary>
    public Guid PlanningIntervalId { get; set; }

    /// <summary>The team the objective belongs to, by id.</summary>
    public Guid TeamId { get; set; }

    /// <summary>The objective itself, the commitment the team makes; required, at most 256 characters.</summary>
    public string Name { get; set; } = default!;

    /// <summary>Optional detail about the objective, at most 1024 characters.</summary>
    public string? Description { get; set; }

    /// <summary>1 Not Started, 2 In Progress, 3 Completed, 4 Canceled, 5 Missed.</summary>
    public int StatusId { get; set; }

    /// <summary>Percent complete, 0–100.</summary>
    public double Progress { get; set; }

    /// <summary>When both dates are given, must be before <c>TargetDate</c>.</summary>
    public DateOnly? StartDate { get; set; }

    /// <summary>Optional day the objective is due to be met.</summary>
    public DateOnly? TargetDate { get; set; }

    /// <summary>Whether the objective is a stretch goal.</summary>
    public bool IsStretch { get; set; }

    /// <summary>When the objective closed, in UTC. Required when the status is Completed, Canceled or Missed, and empty otherwise.</summary>
    public DateTime? ClosedDateUtc { get; set; }

    /// <summary>Display position within the team's objectives.</summary>
    public int? Order { get; set; }

    /// <summary>
    /// Links to add to the objective, separated by semicolons, each written Name|URL — for example
    /// <c>Charter|https://example.com/charter; Team wiki|https://example.com/wiki</c>. A name cannot contain | or ;,
    /// and a ; inside a URL is written %3B. Each URL must be a full http or https address. A malformed entry rejects
    /// the row.
    /// </summary>
    public string? Links { get; set; }

    public ImportPlanningIntervalObjectiveDto ToImportPlanningIntervalObjectiveDto()
    {
        LocalDate? startDate = StartDate?.ToLocalDate();
        LocalDate? targetDate = TargetDate?.ToLocalDate();
        Instant? closedDateUtc = ClosedDateUtc.HasValue ? Instant.FromDateTimeUtc(DateTime.SpecifyKind(ClosedDateUtc.Value, DateTimeKind.Utc)) : null;
        return new ImportPlanningIntervalObjectiveDto(PlanningIntervalId, TeamId, Name, Description, (ObjectiveStatus)StatusId, Progress, startDate, targetDate, IsStretch, closedDateUtc, Order, Links);
    }
}

public sealed class ImportPlanningIntervalObjectivesRequestValidator : CustomValidator<ImportPlanningIntervalObjectivesRequest>
{
    public ImportPlanningIntervalObjectivesRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(o => o.PlanningIntervalId)
            .NotEmpty()
            .WithMessage("A planning interval must be selected.");

        RuleFor(o => o.TeamId)
            .NotEmpty()
            .WithMessage("A plan must be selected.");

        RuleFor(o => o.Name)
            .NotEmpty()
            .MaximumLength(256);

        RuleFor(o => o.Description)
            .MaximumLength(1024);

        RuleFor(o => (ObjectiveStatus)o.StatusId)
            .IsInEnum()
            .WithMessage("A valid status must be selected.");

        RuleFor(o => o.Progress)
            .InclusiveBetween(0.0d, 100.0d)
            .WithMessage("The progress must be between 0 and 100.");

        When(o => o.StartDate.HasValue && o.TargetDate.HasValue, () =>
        {
            RuleFor(o => o.StartDate)
                .LessThan(o => o.TargetDate)
                .WithMessage("The start date must be before the target date.");
        });

        When(o => (ObjectiveStatus)o.StatusId is ObjectiveStatus.Completed or ObjectiveStatus.Canceled or ObjectiveStatus.Missed,
            () => RuleFor(o => o.ClosedDateUtc)
                .NotEmpty()
                    .WithMessage("The ClosedDateUtc can not be empty if the status is Completed or Canceled."))
            .Otherwise(() => RuleFor(o => o.ClosedDateUtc)
                .Empty()
                    .WithMessage("The ClosedDateUtc must be empty if the status is not Completed or Canceled"));
    }
}
