using Wayd.Planning.Application.PlanningIntervals.Commands;

namespace Wayd.Web.Api.Models.Planning.PlanningIntervals;

/// <summary>
/// A new team objective for a planning interval. The objective starts Not Started at 0% progress; creation is
/// refused while the interval's objectives are locked.
/// </summary>
public class CreatePlanningIntervalObjectiveRequest
{
    /// <summary>The planning interval's id; must match the interval id in the path.</summary>
    public Guid PlanningIntervalId { get; set; }

    /// <summary>
    /// Id of the team or team of teams the objective belongs to; required, and it must be taking part in the
    /// interval.
    /// </summary>
    public Guid TeamId { get; set; }

    /// <summary>The objective itself, the commitment the team makes; required, at most 256 characters.</summary>
    public string Name { get; set; } = default!;

    /// <summary>Optional detail about the objective, at most 1024 characters.</summary>
    public string? Description { get; set; }

    /// <summary>Optional day work on the objective starts; when <c>targetDate</c> is also given, it must be earlier.</summary>
    public LocalDate? StartDate { get; set; }

    /// <summary>Optional day the objective is due to be met.</summary>
    public LocalDate? TargetDate { get; set; }

    /// <summary>Whether the objective is a stretch goal rather than a commitment; a stretch objective is not counted in the team's committed objectives for predictability.</summary>
    public bool IsStretch { get; set; }

    /// <summary>Optional sort position among the interval's objectives; omitted leaves the objective unordered.</summary>
    public int? Order { get; set; }

    public CreatePlanningIntervalObjectiveCommand ToCreatePlanningIntervalObjectiveCommand()
    {
        return new CreatePlanningIntervalObjectiveCommand(PlanningIntervalId, TeamId, Name, Description, StartDate, TargetDate, IsStretch, Order);
    }
}

public sealed class CreatePlanningIntervalObjectiveRequestValidator : CustomValidator<CreatePlanningIntervalObjectiveRequest>
{
    public CreatePlanningIntervalObjectiveRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(o => o.TeamId)
            .NotEmpty()
            .WithMessage("A plan must be selected.");

        RuleFor(o => o.Name)
            .NotEmpty()
            .MaximumLength(256);

        RuleFor(o => o.Description)
            .MaximumLength(1024);

        When(o => o.StartDate.HasValue && o.TargetDate.HasValue, () =>
        {
            RuleFor(o => o.StartDate)
                .LessThan(o => o.TargetDate)
                .WithMessage("The start date must be before the target date.");
        });
    }
}
