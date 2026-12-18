using Wayd.Common.Domain.Enums.Organization;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Kpis;
using Wayd.Common.Domain.Metrics;
using Wayd.Common.Domain.Settings;

namespace Wayd.Common.Domain.Tests.Sut.Settings;

public sealed class TeamMetricDefaultsSettingsTests
{
    private static readonly EventActor Actor = EventActor.User("admin-1");
    private static readonly Instant Timestamp = Instant.FromUtc(2026, 12, 13, 9, 0);

    private static MetricDescriptor TeamMetric(string code, params TeamMetricRule[] rules) => new(
        code, code, "Widgets made.", KpiMetricKind.Count, MetricUnit.Sizing, [TeamMetricRule.SubjectType], rules);

    private static readonly MetricDescriptor Flow = TeamMetric("test.defaults.flow",
        new TeamMetricRule(Methodology.Scrum, DefaultPosition: 2), new TeamMetricRule(Methodology.Kanban, DefaultPosition: 1));
    private static readonly MetricDescriptor Pace = TeamMetric("test.defaults.pace",
        new TeamMetricRule(Methodology.Scrum, DefaultPosition: 1), new TeamMetricRule(Methodology.Kanban, RequiresCadence: true, DefaultPosition: 3));
    private static readonly MetricDescriptor Age = TeamMetric("test.defaults.age",
        new TeamMetricRule(Methodology.Scrum), new TeamMetricRule(Methodology.Kanban, DefaultPosition: 2));
    private static readonly MetricDescriptor Promise = TeamMetric("test.defaults.promise",
        new TeamMetricRule(Methodology.Scrum, DefaultPosition: 3));
    private static readonly MetricDescriptor Load = TeamMetric("test.defaults.load",
        new TeamMetricRule(Methodology.Scrum), new TeamMetricRule(Methodology.Kanban));

    private static readonly IReadOnlyCollection<MetricDescriptor> Catalogue = [Load, Promise, Age, Pace, Flow];

    private static MethodologyMetricSet Set(Methodology methodology, string[] metrics, string[]? excluded = null) =>
        new() { Methodology = methodology, Metrics = metrics, Excluded = excluded ?? [] };

    #region DefaultTeamSet

    [Theory]
    [InlineData(Methodology.Scrum, false, new[] { "test.defaults.pace", "test.defaults.flow", "test.defaults.promise" })]
    [InlineData(Methodology.Kanban, true, new[] { "test.defaults.flow", "test.defaults.age", "test.defaults.pace" })]
    [InlineData(Methodology.Kanban, false, new[] { "test.defaults.flow", "test.defaults.age" })]
    public void DefaultTeamSet_ReturnsTheShippedSet_WhenTheMethodologyHasNoChoice(Methodology methodology, bool hasCadence, string[] expected)
    {
        // Arrange
        var settings = new TeamMetricDefaultsSettings().With(Set(Methodology.Scrum == methodology ? Methodology.Kanban : Methodology.Scrum, [Load.Code]));

        // Act
        var set = settings.DefaultTeamSet(methodology, hasCadence, Catalogue);

        // Assert
        set.Select(m => m.Code).Should().Equal(expected);
    }

    [Fact]
    public void DefaultTeamSet_ReturnsTheChoiceInItsOrder()
    {
        // Arrange
        var settings = new TeamMetricDefaultsSettings().With(Set(Methodology.Kanban,
            [Load.Code, Pace.Code, Flow.Code], [Age.Code]));

        // Act
        var set = settings.DefaultTeamSet(Methodology.Kanban, hasCadence: true, Catalogue);

        // Assert
        set.Should().Equal(Load, Pace, Flow);
    }

    [Fact]
    public void DefaultTeamSet_LeavesOutAChosenMetricThatDoesNotApplyToTheTeam()
    {
        // Arrange
        var settings = new TeamMetricDefaultsSettings().With(Set(Methodology.Kanban,
            [Load.Code, Pace.Code, Flow.Code], [Age.Code]));

        // Act
        var set = settings.DefaultTeamSet(Methodology.Kanban, hasCadence: false, Catalogue);

        // Assert
        set.Should().Equal(Load, Flow);
    }

    [Fact]
    public void DefaultTeamSet_SkipsACodeTheCatalogueDoesNotKnow()
    {
        // Arrange
        var settings = new TeamMetricDefaultsSettings().With(Set(Methodology.Kanban,
            ["test.defaults.switched-off", Age.Code, Load.Code], [Flow.Code, Pace.Code]));

        // Act
        var set = settings.DefaultTeamSet(Methodology.Kanban, hasCadence: true, Catalogue);

        // Assert
        set.Should().Equal(Age, Load);
    }

    [Fact]
    public void DefaultTeamSet_MatchesChosenCodesWhateverTheirCasing()
    {
        // Arrange
        var settings = new TeamMetricDefaultsSettings().With(Set(Methodology.Scrum,
            ["TEST.Defaults.Age"], ["test.defaults.flow", "test.defaults.pace", "test.defaults.promise", "test.defaults.load"]));

        // Act
        var set = settings.DefaultTeamSet(Methodology.Scrum, hasCadence: false, Catalogue);

        // Assert
        set.Should().Equal(Age);
    }

    [Fact]
    public void DefaultTeamSet_AppendsMetricsTheChoiceNeverConsidered_WhenTheCatalogueShipsThemInTheSet()
    {
        // Arrange
        var settings = new TeamMetricDefaultsSettings().With(Set(Methodology.Scrum, [Age.Code], [Pace.Code]));

        // Act
        var set = settings.DefaultTeamSet(Methodology.Scrum, hasCadence: false, Catalogue);

        // Assert
        set.Should().Equal(Age, Flow, Promise);
    }

    [Fact]
    public void DefaultTeamSet_KeepsOutAnExcludedMetricTheCatalogueShipsInTheSet()
    {
        // Arrange
        var settings = new TeamMetricDefaultsSettings().With(Set(Methodology.Scrum,
            [Load.Code], [Pace.Code, Flow.Code, Promise.Code, Age.Code]));

        // Act
        var set = settings.DefaultTeamSet(Methodology.Scrum, hasCadence: false, Catalogue);

        // Assert
        set.Should().Equal(Load);
    }

    [Fact]
    public void DefaultTeamSet_ReturnsTheShippedSet_WhenNothingInTheChoiceAppliesToTheTeam()
    {
        // Arrange — Pace needs a cadence, and everything else is left out
        var settings = new TeamMetricDefaultsSettings().With(Set(Methodology.Kanban,
            [Pace.Code], [Flow.Code, Age.Code, Load.Code]));

        // Act
        var set = settings.DefaultTeamSet(Methodology.Kanban, hasCadence: false, Catalogue);

        // Assert
        set.Should().Equal(Flow, Age);
    }

    [Fact]
    public void DefaultTeamSet_ChoosesFromTheRegisteredMetrics_WhenGivenNone()
    {
        // Arrange — registered for the rest of the run; with no default position it changes no shipped set
        var registered = TeamMetric("test.defaults.registered", new TeamMetricRule(Methodology.Kanban));
        MetricCatalogue.Register(registered);
        var settings = new TeamMetricDefaultsSettings().With(Set(Methodology.Kanban, [registered.Code]));

        // Act
        var set = settings.DefaultTeamSet(Methodology.Kanban, hasCadence: false);

        // Assert
        set.Should().NotBeEmpty();
        set[0].Should().BeSameAs(registered);
    }

    #endregion

    #region Choose

    [Fact]
    public void Choose_SavesTheMetricsInOrderAndLeavesOutTheRestThatApply()
    {
        // Arrange
        var settings = new TeamMetricDefaultsSettings();

        // Act
        var changed = settings.Choose(Methodology.Kanban, [Age, Flow], Catalogue);

        // Assert
        changed.For(Methodology.Kanban).Should().Be(Set(Methodology.Kanban, [Age.Code, Flow.Code], [Load.Code, Pace.Code]));
    }

    [Fact]
    public void Choose_KeepsTheOtherMethodologysChoice()
    {
        // Arrange
        var scrum = Set(Methodology.Scrum, [Pace.Code], [Age.Code, Flow.Code, Load.Code, Promise.Code]);
        var settings = new TeamMetricDefaultsSettings().With(scrum);

        // Act
        var changed = settings.Choose(Methodology.Kanban, [Flow], Catalogue);

        // Assert
        changed.For(Methodology.Scrum).Should().Be(scrum);
    }

    [Fact]
    public void Choose_KeepsCodesTheMetricsDoNotHoldWhereTheEarlierChoiceHadThem()
    {
        // Arrange
        var settings = new TeamMetricDefaultsSettings().With(Set(Methodology.Kanban,
            [Flow.Code, "test.defaults.switched-off", Age.Code, "test.defaults.switched-off-last"],
            ["test.defaults.switched-off-left-out", Load.Code]));

        // Act
        var changed = settings.Choose(Methodology.Kanban, [Age, Flow], Catalogue);

        // Assert
        changed.For(Methodology.Kanban).Should().Be(Set(Methodology.Kanban,
            [Age.Code, "test.defaults.switched-off", Flow.Code, "test.defaults.switched-off-last"],
            [Load.Code, Pace.Code, "test.defaults.switched-off-left-out"]));
    }

    [Fact]
    public void Choose_DropsACodeThatNoLongerAppliesToTheMethodology()
    {
        // Arrange — Promise is Scrum only
        var settings = new TeamMetricDefaultsSettings().With(Set(Methodology.Kanban, [Promise.Code, Flow.Code], [Load.Code]));

        // Act
        var changed = settings.Choose(Methodology.Kanban, [Flow], Catalogue);

        // Assert
        changed.For(Methodology.Kanban).Should().Be(Set(Methodology.Kanban, [Flow.Code], [Age.Code, Load.Code, Pace.Code]));
    }

    #endregion

    #region With and Without

    [Fact]
    public void With_ReplacesTheMethodologysChoiceAndKeepsTheOthers()
    {
        // Arrange
        var kanban = Set(Methodology.Kanban, [Flow.Code]);
        var settings = new TeamMetricDefaultsSettings().With(kanban).With(Set(Methodology.Scrum, [Pace.Code]));
        var scrum = Set(Methodology.Scrum, [Age.Code, Pace.Code]);

        // Act
        var changed = settings.With(scrum);

        // Assert
        changed.Methodologies.Should().Equal(scrum, kanban);
        changed.For(Methodology.Scrum).Should().Be(scrum);
    }

    [Fact]
    public void Without_DropsOnlyTheMethodologysChoice()
    {
        // Arrange
        var kanban = Set(Methodology.Kanban, [Flow.Code]);
        var settings = new TeamMetricDefaultsSettings().With(Set(Methodology.Scrum, [Pace.Code])).With(kanban);

        // Act
        var changed = settings.Without(Methodology.Scrum);

        // Assert
        changed.Methodologies.Should().Equal(kanban);
        changed.For(Methodology.Scrum).Should().BeNull();
    }

    #endregion

    #region Equality and storage

    [Fact]
    public void Equals_ComparesTheChoicesByValue()
    {
        // Arrange
        var first = new TeamMetricDefaultsSettings().With(Set(Methodology.Kanban, [Flow.Code, Age.Code], [Load.Code]));
        var second = new TeamMetricDefaultsSettings().With(Set(Methodology.Kanban, [Flow.Code, Age.Code], [Load.Code]));

        // Act
        var equal = first.Equals(second);

        // Assert
        equal.Should().BeTrue();
        first.GetHashCode().Should().Be(second.GetHashCode());
    }

    [Theory]
    [InlineData(Methodology.Scrum, new[] { "test.defaults.flow", "test.defaults.age" }, new[] { "test.defaults.load" })]
    [InlineData(Methodology.Kanban, new[] { "test.defaults.age", "test.defaults.flow" }, new[] { "test.defaults.load" })]
    [InlineData(Methodology.Kanban, new[] { "test.defaults.flow", "test.defaults.age" }, new string[0])]
    [InlineData(Methodology.Kanban, new[] { "test.defaults.flow" }, new[] { "test.defaults.load" })]
    public void Equals_IsFalse_WhenTheChoicesDiffer(Methodology methodology, string[] metrics, string[] excluded)
    {
        // Arrange
        var saved = new TeamMetricDefaultsSettings().With(Set(Methodology.Kanban, [Flow.Code, Age.Code], [Load.Code]));
        var other = new TeamMetricDefaultsSettings().With(Set(methodology, metrics, excluded));

        // Act
        var equal = saved.Equals(other);

        // Assert
        equal.Should().BeFalse();
    }

    [Fact]
    public void Equals_IsFalse_WhenOneHasAChoiceTheOtherDoesNot()
    {
        // Arrange
        var saved = new TeamMetricDefaultsSettings().With(Set(Methodology.Kanban, [Flow.Code]));

        // Act
        var equal = saved.Equals(new TeamMetricDefaultsSettings());

        // Assert
        equal.Should().BeFalse();
    }

    [Fact]
    public void Read_ReturnsTheChoicesSaved()
    {
        // Arrange
        var values = new TeamMetricDefaultsSettings()
            .With(Set(Methodology.Kanban, [Flow.Code, Age.Code], [Load.Code]))
            .With(Set(Methodology.Scrum, [Pace.Code], [Age.Code]));
        var stored = SystemSettingsSection.Create(values, Actor, Timestamp);

        // Act
        var read = SystemSettingsSection.Read<TeamMetricDefaultsSettings>(stored);

        // Assert
        read.Should().Be(values);
        read.For(Methodology.Kanban)!.Metrics.Should().Equal(Flow.Code, Age.Code);
    }

    [Fact]
    public void Change_ChangesNothing_WhenTheChoicesAreThoseSaved()
    {
        // Arrange
        var stored = SystemSettingsSection.Create(
            new TeamMetricDefaultsSettings().With(Set(Methodology.Kanban, [Flow.Code], [Load.Code])), Actor, Timestamp)!;
        stored.ClearDomainEvents();

        // Act
        var changed = stored.Change(
            new TeamMetricDefaultsSettings().With(Set(Methodology.Kanban, [Flow.Code], [Load.Code])), Actor, Timestamp);

        // Assert
        changed.Should().BeFalse();
        stored.DomainEvents.Should().BeEmpty();
    }

    #endregion
}
