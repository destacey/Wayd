using Wayd.Planning.Application.PlanningIntervals.Dtos;
using Wayd.Common.Domain.Enums.Planning;

namespace Wayd.Web.Api.Models.Planning.PlanningIntervals;

/// <summary>
/// One iteration in the list sent to set a planning interval's dates: updates the iteration named by
/// <c>iterationId</c>, or adds a new one when it is null.
/// </summary>
public sealed record PlanningIntervalIterationUpsertRequest
{
    /// <summary>The existing iteration's id, or null to add a new iteration.</summary>
    public Guid? IterationId { get; set; }

    /// <summary>
    /// The iteration's name.
    /// </summary>
    public string Name { get; set; } = default!;

    /// <summary>
    /// The iteration's category: 1 Development, 2 Innovation and Planning.
    /// </summary>
    public int CategoryId { get; set; }

    /// <summary>The iteration's first day.</summary>
    public LocalDate Start { get; set; }

    /// <summary>The iteration's last day.</summary>
    public LocalDate End { get; set; }

    public PlanningIntervalIterationUpsertDto ToPlanningIntervalIterationUpsertDto()
    {
        return new PlanningIntervalIterationUpsertDto(IterationId, Name, (IterationCategory)CategoryId, new LocalDateRange(Start, End));
    }
}

public sealed class PlanningIntervalIterationUpsertRequestValidator : CustomValidator<PlanningIntervalIterationUpsertRequest>
{
    public PlanningIntervalIterationUpsertRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(i => i.Name)
            .NotEmpty()
            .MaximumLength(128);

        RuleFor(c => (IterationCategory)c.CategoryId)
            .IsInEnum()
            .WithMessage(errorMessage: "A valid iteration category must be selected.");

        RuleFor(i => i.Start)
            .NotNull();

        RuleFor(i => i.End)
            .NotNull()
            .Must((iteration, end) => iteration.Start <= end)
                .WithMessage("End date must be greater than or equal to start date");
    }
}