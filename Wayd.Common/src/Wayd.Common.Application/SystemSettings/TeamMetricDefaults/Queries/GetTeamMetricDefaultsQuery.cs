using Wayd.Common.Application.SystemSettings.TeamMetricDefaults.Dtos;
using Wayd.Common.Domain.Enums.Organization;
using Wayd.Common.Domain.Metrics;
using Wayd.Common.Domain.Settings;

namespace Wayd.Common.Application.SystemSettings.TeamMetricDefaults.Queries;

/// <summary>The organization's default team metric set for every methodology.</summary>
public sealed record GetTeamMetricDefaultsQuery : IQuery<TeamMetricDefaultsDto>;

/// <summary>Reads the default sets in effect and lists every metric each methodology could hold.</summary>
public sealed class GetTeamMetricDefaultsQueryHandler(ISettings<TeamMetricDefaultsSettings> settings)
    : IQueryHandler<GetTeamMetricDefaultsQuery, TeamMetricDefaultsDto>
{
    private readonly ISettings<TeamMetricDefaultsSettings> _settings = settings;

    public async Task<TeamMetricDefaultsDto> Handle(GetTeamMetricDefaultsQuery request, CancellationToken cancellationToken)
    {
        var values = await _settings.Get(cancellationToken);
        var metrics = MetricCatalogue.For(TeamMetricRule.SubjectType);

        return new TeamMetricDefaultsDto
        {
            Methodologies = [.. Enum.GetValues<Methodology>().Order().Select(m => ForMethodology(values, m, metrics))],
        };
    }

    /// <summary>One methodology's default set, followed by the metrics that apply to it and are left out.</summary>
    private static MethodologyMetricDefaultsDto ForMethodology(
        TeamMetricDefaultsSettings values, Methodology methodology, IReadOnlyCollection<MetricDescriptor> metrics)
    {
        // With a cadence every metric that applies to the methodology applies to the team, so the set is shown whole.
        var inSet = values.DefaultTeamSet(methodology, hasCadence: true, metrics);
        var rules = metrics
            .Select(m => (Metric: m, Rule: m.TeamRules.FirstOrDefault(r => r.Methodology == methodology)))
            .Where(p => p.Rule is not null)
            .ToDictionary(p => p.Metric.Code, p => p.Rule!, StringComparer.OrdinalIgnoreCase);

        var leftOut = metrics
            .Where(m => rules.ContainsKey(m.Code) && !inSet.Contains(m))
            .OrderBy(m => m.Name, StringComparer.OrdinalIgnoreCase);

        return new MethodologyMetricDefaultsDto
        {
            Methodology = methodology,
            IsCustomized = values.For(methodology) is not null,
            Metrics =
            [
                .. inSet.Select((m, i) => ToDto(m, rules[m.Code], i + 1)),
                .. leftOut.Select(m => ToDto(m, rules[m.Code], null)),
            ],
        };
    }

    /// <summary>The metric as a default set lists it, at <paramref name="position"/> or left out.</summary>
    private static TeamMetricDefaultsMetricDto ToDto(MetricDescriptor metric, TeamMetricRule rule, int? position) => new()
    {
        Code = metric.Code,
        Name = metric.Name,
        Description = metric.Description,
        RequiresCadence = rule.RequiresCadence,
        Position = position,
    };
}
