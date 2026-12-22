using Bogus;
using CsvHelper;

namespace Wayd.Tools.DataGeneration.Cli.Generation;

/// <summary>
/// One metric of a delivery team's own metric set, at its position in the order the team shows them. A window or
/// sampling left null follows the metric's default, as a team that never changed it would. A sampling percentile is
/// set exactly when its statistic is.
/// </summary>
[CsvRecord]
public sealed partial record TeamMetricChoiceModel(
    string TeamCode,
    int Position,
    string MetricCode,
    bool ShowOnHome,
    int? WindowDays = null,
    string? SamplingStatistic = null,
    int? SamplingPercentile = null);

/// <summary>
/// Chooses a metric set of its own for about a third of the delivery teams, so a seeded organization shows teams that
/// changed their metrics beside teams on the default. A seeded team is Kanban, so a set is drawn from the metrics
/// that apply to every team: two to four of cycle time, throughput, work in progress and oldest item age, in an
/// order of the team's, some read over another window or sampled otherwise. Teams of teams take no set.
/// </summary>
public sealed class TeamMetricSetGenerator
{
    /// <summary>The area name this generator draws its seed under.</summary>
    public const string AreaName = "organization.metric-sets";

    /// <summary>The team cycle time metric's code.</summary>
    public const string CycleTime = "work.team-cycle-time";

    /// <summary>The team throughput metric's code.</summary>
    public const string Throughput = "work.team-throughput";

    /// <summary>The team work in progress metric's code.</summary>
    public const string WorkInProgress = "work.team-work-in-progress";

    /// <summary>The team oldest item age metric's code.</summary>
    public const string OldestItemAge = "work.team-oldest-item-age";

    /// <summary>The share of delivery teams that keep a set of their own.</summary>
    private const double OwnSetFraction = 1.0 / 3;

    private static readonly string[] KanbanMetrics = [CycleTime, Throughput, WorkInProgress, OldestItemAge];

    /// <summary>Windows other than cycle time's default of 90 days, all within the 7 to 365 a window takes.</summary>
    private static readonly int[] CycleTimeWindows = [30, 60, 180];

    /// <summary>Windows other than throughput's default of 14 days.</summary>
    private static readonly int[] ThroughputWindows = [7, 28, 30];

    private readonly OrgStructure _org;
    private readonly Faker _faker;

    /// <summary>Draws from the generation's seed under <see cref="AreaName"/>.</summary>
    public TeamMetricSetGenerator(OrgStructure org, GenerationContext context)
    {
        _org = org;

        // A stream of its own, so the organization is the same with or without metric sets.
        _faker = new Faker { Random = new Randomizer(context.SeedFor(AreaName)) };
    }

    /// <summary>Every chosen team's metrics, team by team in code order, each team's in the order it shows them.</summary>
    public IReadOnlyList<TeamMetricChoiceModel> Generate()
    {
        var teams = _org.ValueStreams.SelectMany(v => v.Arts).SelectMany(a => a.Teams).ToList();
        if (teams.Count == 0)
            return [];

        var count = Math.Max(1, (int)Math.Round(teams.Count * OwnSetFraction));
        var chosen = _faker.PickRandom(teams, count).OrderBy(t => t.TeamCode, StringComparer.Ordinal).ToList();

        return [.. chosen.SelectMany(Choose)];
    }

    /// <summary>Two to four of the Kanban metrics in the team's order, most teams leading with cycle time when they kept it.</summary>
    private List<TeamMetricChoiceModel> Choose(TeamNode team)
    {
        var metrics = _faker.PickRandom(KanbanMetrics, _faker.Random.Int(2, KanbanMetrics.Length)).ToList();
        if (_faker.Random.Bool(0.7f) && metrics.Remove(CycleTime))
            metrics.Insert(0, CycleTime);

        return [.. metrics.Select((code, position) => code switch
        {
            CycleTime => CycleTimeChoice(team.TeamCode, position),
            Throughput => new TeamMetricChoiceModel(team.TeamCode, position, code, ShowOnHome(),
                _faker.Random.Bool(0.5f) ? _faker.PickRandom(ThroughputWindows) : null),
            _ => new TeamMetricChoiceModel(team.TeamCode, position, code, ShowOnHome()),
        })];
    }

    /// <summary>Cycle time, over its default window or another, and half the time sampled as the team prefers.</summary>
    private TeamMetricChoiceModel CycleTimeChoice(string teamCode, int position)
    {
        var showOnHome = ShowOnHome();
        int? window = _faker.Random.Bool(0.5f) ? _faker.PickRandom(CycleTimeWindows) : null;
        if (!_faker.Random.Bool(0.5f))
            return new TeamMetricChoiceModel(teamCode, position, CycleTime, showOnHome, window);

        return new TeamMetricChoiceModel(teamCode, position, CycleTime, showOnHome, window,
            _faker.PickRandom("Median", "Average"), _faker.Random.Bool(0.5f) ? 85 : 100);
    }

    /// <summary>Most teams show a metric on the home page too.</summary>
    private bool ShowOnHome() => _faker.Random.Bool(0.8f);
}
