using Wayd.Common.Domain.Enums.Organization;
using Wayd.Common.Domain.Kpis;
using Wayd.Common.Domain.Metrics;

namespace Wayd.Common.Application.Tests.Infrastructure;

/// <summary>
/// Team metrics for the default team metric set tests, registered in the process-wide <see cref="MetricCatalogue"/>.
/// The handlers read every team metric in the catalogue, so these must be the only ones: <see cref="Register"/>
/// fails loudly when another test registers a team metric, rather than leaving these tests to fail obscurely.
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

    /// <summary>Registers every metric above, and checks no other team metric is registered. Idempotent.</summary>
    /// <exception cref="InvalidOperationException">Another team metric is registered in the catalogue.</exception>
    public static void Register()
    {
        MetricDescriptor[] metrics = [Pace, Flow, Age, Load];
        MetricCatalogue.Register(metrics);

        var others = MetricCatalogue.For(TeamMetricRule.SubjectType).Except(metrics).Select(m => m.Code).ToList();
        if (others.Count > 0)
            throw new InvalidOperationException(
                $"The default team metric set tests expect only their own team metrics, but {string.Join(", ", others)} are registered too.");
    }

    private static MetricDescriptor Metric(string code, string name, params TeamMetricRule[] rules) => new(
        code, name, $"{name} of widgets.", KpiMetricKind.Count, MetricUnit.Sizing, [TeamMetricRule.SubjectType], rules);
}
