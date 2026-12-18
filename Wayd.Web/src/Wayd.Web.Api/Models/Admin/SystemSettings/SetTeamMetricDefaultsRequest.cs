using Wayd.Common.Application.SystemSettings.TeamMetricDefaults.Commands;
using Wayd.Common.Domain.Enums.Organization;
using Wayd.Common.Domain.Metrics;
using Wayd.Common.Domain.Settings;

namespace Wayd.Web.Api.Models.Admin.SystemSettings;

/// <summary>The metrics in a methodology's default team set, in order, replacing the current choice for it.</summary>
public sealed record SetTeamMetricDefaultsRequest
{
    /// <summary>
    /// The codes of the metrics in the default set, in the order teams show them: at least one, each once, each a
    /// metric that applies to teams of the methodology, and at least one that teams without a reporting cadence can
    /// show. Every other metric that applies is left out.
    /// </summary>
    public List<string> Metrics { get; set; } = [];

    /// <summary>The command that saves the set for <paramref name="methodology"/>.</summary>
    public SetTeamMetricDefaultsCommand ToSetTeamMetricDefaultsCommand(Methodology methodology) => new(methodology, Metrics);
}

/// <summary>Checks the request's shape; whether each code names a metric that applies is the command's check.</summary>
public sealed class SetTeamMetricDefaultsRequestValidator : CustomValidator<SetTeamMetricDefaultsRequest>
{
    /// <summary>Builds the rules.</summary>
    public SetTeamMetricDefaultsRequestValidator()
    {
        RuleFor(r => r.Metrics)
            .Cascade(CascadeMode.Stop)
            .NotNull()
            .Must(m => m.Count >= TeamMetricDefaultsSettings.MinMetrics)
            .WithMessage($"A default set holds at least {TeamMetricDefaultsSettings.MinMetrics} metric.")
            .Must(m => m.Select(c => c?.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() == m.Count)
            .WithMessage("A default set names each metric once.");

        RuleForEach(r => r.Metrics)
            .NotEmpty()
            .MaximumLength(MetricDescriptor.CodeMaxLength);
    }
}
