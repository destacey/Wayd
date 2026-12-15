using Wayd.Common.Domain.Metrics;
using Wayd.Common.Domain.Settings;

namespace Wayd.Common.Application.SystemSettings.TeamMetricDefaults;

/// <summary>
/// Holds the organization's default team metric sets to one choice per methodology, each naming a metric at most
/// once.
/// </summary>
/// <remarks>
/// Checks only what holds whatever the catalogue holds. Whether a metric applies to a methodology is the command's
/// check, on the set it changes: the store validates the whole section on every save, so a metric that stopped
/// applying to one methodology would otherwise block every save of the other.
/// </remarks>
public sealed class TeamMetricDefaultsSettingsValidator : AbstractValidator<TeamMetricDefaultsSettings>
{
    /// <summary>Builds the rules.</summary>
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
}
