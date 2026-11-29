namespace Wayd.Work.Application.WorkItems.Queries;

/// <summary>The date rules both cycle time queries share.</summary>
internal static class CycleTimeRangeRules
{
    /// <summary>Both ends or neither, and the last day not before the first.</summary>
    public static void Apply<T>(AbstractValidator<T> validator, Func<T, LocalDate?> from, Func<T, LocalDate?> to)
    {
        validator.RuleFor(q => q)
            .Must(q => from(q).HasValue == to(q).HasValue)
            .WithMessage("Give both from and to dates, or neither for the default range.");

        validator.RuleFor(q => q)
            .Must(q => !from(q).HasValue || !to(q).HasValue || to(q)!.Value >= from(q)!.Value)
            .WithMessage("The end date must not be before the start date.");
    }
}
