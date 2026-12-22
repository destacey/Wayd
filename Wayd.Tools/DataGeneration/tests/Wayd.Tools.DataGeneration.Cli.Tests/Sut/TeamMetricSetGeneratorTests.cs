using AwesomeAssertions;
using Wayd.Tools.DataGeneration.Cli.Generation;
using static Wayd.Tools.DataGeneration.Cli.Generation.TeamMetricSetGenerator;

namespace Wayd.Tools.DataGeneration.Cli.Tests.Sut;

/// <summary>
/// The generated team metric sets, checked against what the save metric set endpoint accepts for a Kanban team. A
/// set breaking one of its rules is refused at seed time.
/// </summary>
public class TeamMetricSetGeneratorTests
{
    private static readonly DateOnly _asOf = new(2026, 6, 15);

    private static GeneratedOrg Generate(int seed = 1234) =>
        new OrgGenerator(new OrgOptions { ValueStreams = 3, Teams = 18 }, new GenerationContext { AsOf = _asOf, Seed = seed }).Generate();

    private static readonly GeneratedOrg _org = Generate();

    [Fact]
    public void Generate_GivesAboutAThirdOfTheDeliveryTeamsASetOfTheirOwn_AndNoTeamOfTeams()
    {
        // Arrange
        var teams = _org.Structure.ValueStreams.SelectMany(v => v.Arts).SelectMany(a => a.Teams).Select(t => t.TeamCode).ToList();

        // Act
        var withSets = _org.MetricSets.Select(m => m.TeamCode).Distinct().ToList();

        // Assert
        teams.Should().NotBeEmpty();
        withSets.Should().BeSubsetOf(teams);
        withSets.Should().HaveCount((int)Math.Round(teams.Count / 3.0));
    }

    [Fact]
    public void Generate_GivesEachSetTwoToFourDistinctKanbanMetrics_InPositionOrder()
    {
        // Arrange
        string[] kanban = [CycleTime, Throughput, WorkInProgress, OldestItemAge];

        // Act
        var sets = _org.MetricSets.GroupBy(m => m.TeamCode).ToList();

        // Assert
        sets.Should().NotBeEmpty().And.AllSatisfy(set =>
        {
            var metrics = set.ToList();
            metrics.Should().HaveCount(c => c >= 2 && c <= 4);
            metrics.Select(m => m.MetricCode).Should().OnlyHaveUniqueItems().And.BeSubsetOf(kanban);
            metrics.Select(m => m.Position).Should().Equal(Enumerable.Range(0, metrics.Count));
        });
    }

    [Fact]
    public void Generate_SetsAWindowOnlyWhereTheMetricTakesOne_WithinItsLimits()
    {
        // Arrange & Act
        var windowed = _org.MetricSets.Where(m => m.WindowDays is not null).ToList();

        // Assert
        windowed.Should().NotBeEmpty().And.AllSatisfy(m =>
        {
            m.MetricCode.Should().BeOneOf(CycleTime, Throughput);
            m.WindowDays.Should().BeInRange(7, 365);
        });
    }

    [Fact]
    public void Generate_SamplesOnlyCycleTime_WithAStatisticTheApiKnowsAndAPercentile()
    {
        // Arrange & Act
        var sampled = _org.MetricSets.Where(m => m.SamplingStatistic is not null || m.SamplingPercentile is not null).ToList();

        // Assert
        sampled.Should().NotBeEmpty().And.AllSatisfy(m =>
        {
            m.MetricCode.Should().Be(CycleTime);
            m.SamplingStatistic.Should().BeOneOf("Average", "Median");
            m.SamplingPercentile.Should().BeInRange(1, 100);
        });
    }

    [Fact]
    public void Generate_ChoosesTheSameSets_ForTheSameSeed()
    {
        // Arrange & Act
        var again = Generate();

        // Assert
        again.MetricSets.Should().Equal(_org.MetricSets);
    }
}
