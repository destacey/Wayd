using Wayd.Common.Domain.Enums.Organization;
using Wayd.Common.Domain.Kpis;
using Wayd.Common.Domain.Metrics;

namespace Wayd.Common.Application.Tests.Infrastructure;

/// <summary>
/// Team metrics for the default team metric set tests, registered in the process-wide <see cref="MetricCatalogue"/>.
/// No other test in this project registers a team metric, so these are every team metric the handlers see.
/// </summary>
internal static class TestTeamMetrics
{
    /// <summary>Scrum only, first in its default set.</summary>
    public static readonly MetricDescriptor Pace = Metric("test.team-defaults.pace", "Pace",
        new TeamMetricRule(Methodology.Scrum, DefaultPosition: 1));

    /// <summary>Both methodologies; second for Scrum, first for Kanban.</summary>
    public static readonly MetricDescriptor Flow = Metric("test.team-defaults.flow", "Flow",
        new TeamMetricRule(Methodology.Scrum, DefaultPosition: 2),
        new TeamMetricRule(Methodology.Kanban, DefaultPosition: 1));

    /// <summary>Both methodologies, in neither default set; Kanban only with a cadence.</summary>
    public static readonly MetricDescriptor Age = Metric("test.team-defaults.age", "Age",
        new TeamMetricRule(Methodology.Scrum),
        new TeamMetricRule(Methodology.Kanban, RequiresCadence: true));

    /// <summary>Kanban only, second in its default set.</summary>
    public static readonly MetricDescriptor Load = Metric("test.team-defaults.load", "Load",
        new TeamMetricRule(Methodology.Kanban, DefaultPosition: 2));

    /// <summary>Registers every metric above. Idempotent.</summary>
    public static void Register() => MetricCatalogue.Register(Pace, Flow, Age, Load);

    private static MetricDescriptor Metric(string code, string name, params TeamMetricRule[] rules) => new(
        code, name, $"{name} of widgets.", KpiMetricKind.Count, MetricUnit.Sizing, [TeamMetricRule.SubjectType], rules);
}
