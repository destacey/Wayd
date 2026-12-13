using Wayd.Common.Domain.Metrics;
using Wayd.Common.Domain.Settings;

namespace Wayd.Common.Application.SystemSettings.TeamMetricDefaults;

/// <summary>
/// Holds the organization's default team metric sets to one choice per methodology, each naming a metric at most
/// once and only metrics that apply to it.
/// </summary>
/// <remarks>
/// A code the catalogue does not know passes: it is a metric whose module is switched off, kept so switching it back
/// on restores the choice. Whether a caller may name such a code is the command's decision, not the section's.
/// </remarks>
public sealed class TeamMetricDefaultsSettingsValidator : AbstractValidator<TeamMetricDefaultsSettings>
{
    public TeamMetricDefaultsSettingsValidator()
    {
        RuleFor(s => s.Methodologies)
            .Must(HaveOneSetPerMethodology)
            .WithMessage("Choose at most one default set per methodology.");

        RuleForEach(s => s.Methodologies)
            .NotNull()
            .ChildRules(set =>
            {
                set.RuleFor(s => s.Methodology).IsInEnum();

                set.RuleFor(s => s.Metrics.Count)
                    .GreaterThanOrEqualTo(TeamMetricDefaultsSettings.MinMetrics)
                    .WithMessage($"A default set holds at least {TeamMetricDefaultsSettings.MinMetrics} metric.")
                    .OverridePropertyName(nameof(MethodologyMetricSet.Metrics));

                set.RuleForEach(s => s.Metrics.Concat(s.Excluded))
                    .NotEmpty()
                    .MaximumLength(MetricDescriptor.CodeMaxLength)
                    .OverridePropertyName(nameof(MethodologyMetricSet.Metrics));

                set.RuleFor(s => s)
                    .Must(NameEachMetricOnce)
                    .WithMessage("A default set names each metric once, either in the set or left out of it.")
                    .OverridePropertyName(nameof(MethodologyMetricSet.Metrics));

                set.RuleFor(s => s)
                    .Must(NameOnlyMetricsThatApply)
                    .WithMessage(s => $"Every metric in the {s.Methodology} default set must apply to {s.Methodology} teams.")
                    .OverridePropertyName(nameof(MethodologyMetricSet.Metrics));
            });
    }

    /// <summary>Whether no methodology has two choices.</summary>
    private static bool HaveOneSetPerMethodology(IReadOnlyList<MethodologyMetricSet> sets)
    {
        var methodologies = sets.Where(s => s is not null).Select(s => s.Methodology).ToList();
        return methodologies.Distinct().Count() == methodologies.Count;
    }

    /// <summary>Whether no code appears twice across the set and what it leaves out.</summary>
    private static bool NameEachMetricOnce(MethodologyMetricSet set)
    {
        var codes = set.Metrics.Concat(set.Excluded).ToList();
        return codes.Distinct(StringComparer.OrdinalIgnoreCase).Count() == codes.Count;
    }

    /// <summary>Whether every code the catalogue knows names a metric that applies to the set's methodology.</summary>
    private static bool NameOnlyMetricsThatApply(MethodologyMetricSet set) =>
        set.Metrics.Concat(set.Excluded).All(code =>
            MetricCatalogue.Resolve(code) is not { IsSuccess: true } resolved
            || resolved.Value.TeamRules.Any(r => r.Methodology == set.Methodology));
}
