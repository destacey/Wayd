using Wayd.Planning.Application.PlanningIntervals.Commands;
using Wayd.Common.Domain.Enums.Planning;

namespace Wayd.Web.Api.Models.Planning.PlanningIntervals;

/// <summary>
/// The full replacement values for a planning interval objective: every field is set from the body, so an
/// omitted optional field is cleared. While the interval's objectives are locked, <c>name</c> and
/// <c>isStretch</c> keep their current values.
/// </summary>
public class UpdatePlanningIntervalObjectiveRequest
{
    /// <summary>The planning interval's id; must match the interval id in the path.</summary>
    public Guid PlanningIntervalId { get; set; }

    /// <summary>The objective's id; must match the objective id in the path.</summary>
    public Guid ObjectiveId { get; set; }

    /// <summary>The objective itself, the commitment the team makes; required, at most 256 characters.</summary>
    public string Name { get; set; } = default!;

    /// <summary>Detail about the objective, at most 1024 characters; null clears it.</summary>
    public string? Description { get; set; }

    /// <summary>
    /// The objective's status: 1 Not Started, 2 In Progress, 3 Completed, 4 Canceled, 5 Missed. Completed,
    /// Canceled and Missed close the objective.
    /// </summary>
    public int StatusId { get; set; }

    /// <summary>Percent complete, 0 to 100.</summary>
    public double Progress { get; set; }

    /// <summary>Day work on the objective starts, or null to clear it; when <c>targetDate</c> is also given, it must be earlier.</summary>
    public LocalDate? StartDate { get; set; }

    /// <summary>Day the objective is due to be met, or null to clear it.</summary>
    public LocalDate? TargetDate { get; set; }

    /// <summary>Whether the objective is a stretch goal rather than a commitment; omitted means false.</summary>
    public bool IsStretch { get; set; }

    public UpdatePlanningIntervalObjectiveCommand ToUpdatePlanningIntervalObjectiveCommand()
    {
        return new UpdatePlanningIntervalObjectiveCommand(PlanningIntervalId, ObjectiveId, Name, Description, (ObjectiveStatus)StatusId, Progress, StartDate, TargetDate, IsStretch);
    }
}

public sealed class UpdatePlanningIntervalObjectiveRequestValidator : CustomValidator<UpdatePlanningIntervalObjectiveRequest>
{
    public UpdatePlanningIntervalObjectiveRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(o => o.Name)
            .NotEmpty()
            .MaximumLength(256);

        RuleFor(o => o.Description)
            .MaximumLength(1024);

        RuleFor(o => (ObjectiveStatus)o.StatusId)
            .IsInEnum()
            .WithMessage("A valid objective status must be selected.");

        RuleFor(o => o.Progress)
            .InclusiveBetween(0.0d, 100.0d)
            .WithMessage("The progress must be between 0 and 100.");

        When(o => o.StartDate.HasValue && o.TargetDate.HasValue, () =>
        {
            RuleFor(r => r.StartDate)
                .LessThan(r => r.TargetDate)
                .WithMessage("The start date must be before the target date.");
        });
    }
}
