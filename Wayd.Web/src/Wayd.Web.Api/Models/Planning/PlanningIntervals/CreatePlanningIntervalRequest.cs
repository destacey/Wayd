using Wayd.Planning.Application.PlanningIntervals.Commands;

namespace Wayd.Web.Api.Models.Planning.PlanningIntervals;

/// <summary>
/// A new planning interval, with the cadence its iterations are generated from.
/// </summary>
public sealed record CreatePlanningIntervalRequest
{
    /// <summary>The planning interval's name, at most 128 characters.</summary>
    public string Name { get; set; } = default!;

    /// <summary>What the planning interval is for, at most 2048 characters.</summary>
    public string? Description { get; set; }

    /// <summary>The planning interval's first day.</summary>
    public LocalDate Start { get; set; }

    /// <summary>The planning interval's last day, on or after <c>start</c>.</summary>
    public LocalDate End { get; set; }

    /// <summary>
    /// The length in weeks of each iteration generated inside the interval, greater than 0.
    /// </summary>
    public int IterationWeeks { get; set; }

    /// <summary>
    /// Prefixes each generated iteration's name, which is otherwise its sequence number.
    /// </summary>
    public string? IterationPrefix { get; set; }

    public CreatePlanningIntervalCommand ToCreatePlanningIntervalCommand()
    {
        return new CreatePlanningIntervalCommand(Name, Description, new LocalDateRange(Start, End), IterationWeeks, IterationPrefix);
    }
}

public sealed class CreatePlanningIntervalRequestValidator : CustomValidator<CreatePlanningIntervalRequest>
{
    public CreatePlanningIntervalRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(t => t.Name)
            .NotEmpty()
            .MaximumLength(128);

        RuleFor(t => t.Description)
            .MaximumLength(2048);

        RuleFor(t => t.Start)
            .NotNull();

        RuleFor(t => t.End)
            .NotNull()
            .Must((interval, end) => interval.Start <= end)
                .WithMessage("End date must be greater than or equal to start date");

        RuleFor(t => t.IterationWeeks)
            .GreaterThan(0);
    }
}
