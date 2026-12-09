using Wayd.Planning.Application.PlanningIntervals.Commands;

namespace Wayd.Web.Api.Models.Planning.PlanningIntervals;

/// <summary>
/// A planning interval's dates and its complete list of iterations. The list replaces the current one: an
/// iteration left out is deleted.
/// </summary>
public sealed record ManagePlanningIntervalDatesRequest
{
    /// <summary>The planning interval's id; required and must match the id in the path.</summary>
    public Guid Id { get; set; }

    /// <summary>The planning interval's first day.</summary>
    public LocalDate Start { get; set; }

    /// <summary>The planning interval's last day, on or after <c>start</c>.</summary>
    public LocalDate End { get; set; }

    /// <summary>
    /// The planning interval's iterations.
    /// </summary>
    public List<PlanningIntervalIterationUpsertRequest> Iterations { get; set; } = [];

    public ManagePlanningIntervalDatesCommand ToManagePlanningIntervalDatesCommand()
    {
        var iterations = Iterations.Select(i => i.ToPlanningIntervalIterationUpsertDto());
        return new ManagePlanningIntervalDatesCommand(Id, new LocalDateRange(Start, End), iterations);
    }
}

public sealed class ManagePlanningIntervalCalendarRequestValidator : CustomValidator<ManagePlanningIntervalDatesRequest>
{
    public ManagePlanningIntervalCalendarRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(t => t.Id)
            .NotEmpty();

        RuleFor(t => t.Start)
            .NotNull();

        RuleFor(t => t.End)
            .NotNull()
            .Must((interval, end) => interval.Start <= end)
                .WithMessage("End date must be greater than or equal to start date");
    }
}
