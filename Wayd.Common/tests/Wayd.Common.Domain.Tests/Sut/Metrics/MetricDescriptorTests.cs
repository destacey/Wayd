using Wayd.Common.Domain.Enums.Organization;
using Wayd.Common.Domain.Kpis;
using Wayd.Common.Domain.Metrics;

namespace Wayd.Common.Domain.Tests.Sut.Metrics;

public sealed class MetricDescriptorTests
{
    private static MetricDescriptor Metric(
        IReadOnlyCollection<TeamMetricRule>? teamRules = null,
        KpiSampling? defaultSampling = null,
        string code = " test.metrics.descriptor ") => new(
        code,
        "Widget velocity",
        "Widgets finished per period.",
        KpiMetricKind.Count,
        MetricUnit.Sizing,
        [teamRules is { Count: > 0 } ? TeamMetricRule.SubjectType : "test.metrics.descriptor-subject"],
        teamRules,
        defaultSampling);

    [Fact]
    public void Constructor_ShouldTrimItsCode()
    {
        // Act
        var metric = Metric();

        // Assert
        metric.Code.Should().Be("test.metrics.descriptor");
    }

    [Fact]
    public void Constructor_ShouldRefuse_AKindThatIsNotDefined()
    {
        // Act
        var create = () => new MetricDescriptor("test.metrics.kind", "Widgets", "Widgets made.", (KpiMetricKind)99, MetricUnit.None, ["test.metrics.descriptor-subject"]);

        // Assert
        create.Should().Throw<ArgumentException>().WithParameterName("kind");
    }

    [Fact]
    public void Constructor_ShouldRefuse_AMetricForTeamsWithNoTeamRule()
    {
        // Act
        var create = () => new MetricDescriptor("test.metrics.no-rules", "Widgets", "Widgets made.", KpiMetricKind.Count, MetricUnit.None, [" ORGANIZATION.team "]);

        // Assert
        create.Should().Throw<ArgumentException>().WithParameterName("teamRules");
    }

    [Fact]
    public void Constructor_ShouldRefuse_TeamRulesOnAMetricNotForTeams()
    {
        // Act
        var create = () => new MetricDescriptor(
            "test.metrics.misplaced-rules", "Widgets", "Widgets made.", KpiMetricKind.Count, MetricUnit.None, ["test.metrics.project"],
            [new TeamMetricRule(Methodology.Scrum, DefaultPosition: 5)]);

        // Assert
        create.Should().Throw<ArgumentException>().WithParameterName("teamRules");
    }

    [Fact]
    public void Constructor_ShouldRefuse_ANullTeamRule()
    {
        // Act
        var create = () => Metric([new TeamMetricRule(Methodology.Scrum), null!]);

        // Assert
        create.Should().Throw<ArgumentException>().WithParameterName("teamRules");
    }

    [Fact]
    public void TeamRules_ShouldBeOrderedByMethodology()
    {
        // Act
        var metric = Metric([new TeamMetricRule(Methodology.Kanban), new TeamMetricRule(Methodology.Scrum)]);

        // Assert
        metric.TeamRules.Select(r => r.Methodology).Should().Equal(Methodology.Scrum, Methodology.Kanban);
    }

    [Fact]
    public void AppliesTo_ShouldMatchItsSubjectTypesWhateverTheCasingOrPadding()
    {
        // Arrange
        var metric = new MetricDescriptor("test.metrics.applies", "Widgets", "Widgets made.", KpiMetricKind.Count, MetricUnit.None, [" test.metrics.descriptor-subject "]);

        // Act
        var matches = metric.AppliesTo("TEST.metrics.descriptor-subject");
        var other = metric.AppliesTo("test.metrics.other");

        // Assert
        matches.Should().BeTrue();
        other.Should().BeFalse();
    }

    [Fact]
    public void Constructor_ShouldRefuse_ACodeLongerThanTheColumnsHold()
    {
        // Act
        var create = () => Metric(code: new string('x', MetricDescriptor.CodeMaxLength + 1));

        // Assert
        create.Should().Throw<ArgumentException>().WithParameterName("code");
    }

    [Fact]
    public void Constructor_ShouldRefuse_ADefaultSamplingThatIsNotValid()
    {
        // Act
        var create = () => Metric(defaultSampling: KpiSampling.MedianOfAll with { Percentile = 0 });

        // Assert
        create.Should().Throw<ArgumentException>().WithParameterName("defaultSampling");
    }

    [Fact]
    public void Constructor_ShouldRefuse_TwoRulesForOneMethodology()
    {
        // Act
        var create = () => Metric([new TeamMetricRule(Methodology.Kanban), new TeamMetricRule(Methodology.Kanban, RequiresCadence: true)]);

        // Assert
        create.Should().Throw<ArgumentException>().WithParameterName("teamRules");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Constructor_ShouldRefuse_ADefaultPositionBelowOne(int position)
    {
        // Act
        var create = () => Metric([new TeamMetricRule(Methodology.Scrum, DefaultPosition: position)]);

        // Assert
        create.Should().Throw<ArgumentException>().WithParameterName("teamRules");
    }

    [Fact]
    public void Constructor_ShouldRefuse_ARuleForAnUndefinedMethodology()
    {
        // Act
        var create = () => Metric([new TeamMetricRule((Methodology)99)]);

        // Assert
        create.Should().Throw<ArgumentException>().WithParameterName("teamRules");
    }

    [Theory]
    [InlineData(Methodology.Scrum, false, true)]
    [InlineData(Methodology.Scrum, true, true)]
    [InlineData(Methodology.Kanban, true, true)]
    [InlineData(Methodology.Kanban, false, false)]
    public void AppliesToTeam_ShouldFollowTheMethodologysRule_AndItsCadence(Methodology methodology, bool hasCadence, bool expected)
    {
        // Arrange
        var metric = Metric([new TeamMetricRule(Methodology.Scrum), new TeamMetricRule(Methodology.Kanban, RequiresCadence: true)]);

        // Act
        var applies = metric.AppliesToTeam(methodology, hasCadence);

        // Assert
        applies.Should().Be(expected);
    }

    [Fact]
    public void AppliesToTeam_ShouldBeFalse_ForAMethodologyWithNoRule()
    {
        // Arrange
        var metric = Metric([new TeamMetricRule(Methodology.Scrum)]);

        // Act
        var applies = metric.AppliesToTeam(Methodology.Kanban, true);

        // Assert
        applies.Should().BeFalse();
    }

    [Theory]
    [InlineData(Methodology.Scrum, false, 2)]
    [InlineData(Methodology.Kanban, true, 5)]
    [InlineData(Methodology.Kanban, false, null)]
    public void DefaultPosition_ShouldBeTheMethodologysPosition_OnlyWhereTheMetricApplies(Methodology methodology, bool hasCadence, int? expected)
    {
        // Arrange
        var metric = Metric(
        [
            new TeamMetricRule(Methodology.Scrum, DefaultPosition: 2),
            new TeamMetricRule(Methodology.Kanban, RequiresCadence: true, DefaultPosition: 5),
        ]);

        // Act
        var position = metric.DefaultPosition(methodology, hasCadence);

        // Assert
        position.Should().Be(expected);
    }

    [Fact]
    public void DefaultPosition_ShouldBeNull_WhereTheMetricAppliesButIsNotInTheDefaultSet()
    {
        // Arrange
        var metric = Metric([new TeamMetricRule(Methodology.Scrum)]);

        // Act
        var position = metric.DefaultPosition(Methodology.Scrum, false);

        // Assert
        position.Should().BeNull();
        metric.AppliesToTeam(Methodology.Scrum, false).Should().BeTrue();
    }

    [Fact]
    public void TakesSampling_ShouldFollowWhetherItHasADefaultSampling()
    {
        // Act
        var sampled = Metric(defaultSampling: KpiSampling.AverageOfAll);
        var unsampled = Metric();

        // Assert
        sampled.TakesSampling.Should().BeTrue();
        unsampled.TakesSampling.Should().BeFalse();
    }
}
