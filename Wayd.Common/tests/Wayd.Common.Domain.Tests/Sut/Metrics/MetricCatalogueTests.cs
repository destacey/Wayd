using Wayd.Common.Domain.Enums;
using Wayd.Common.Domain.Enums.Organization;
using Wayd.Common.Domain.Kpis;
using Wayd.Common.Domain.Metrics;

namespace Wayd.Common.Domain.Tests.Sut.Metrics;

/// <summary>
/// The catalogue is process-wide, so each test registers codes of its own and default positions no other test
/// uses.
/// </summary>
public sealed class MetricCatalogueTests
{
    private static MetricDescriptor Metric(
        string code,
        string name = "Widget count",
        string subjectType = "test.metrics.catalogue-subject",
        params TeamMetricRule[] teamRules) => new(
        code,
        name,
        "Widgets made.",
        KpiMetricKind.Count,
        MetricUnit.Sizing,
        [subjectType],
        teamRules);

    [Fact]
    public void Resolve_ShouldFindARegisteredMetricWhateverTheCasingOrPadding()
    {
        // Arrange
        var metric = Metric("test.metrics.catalogue-resolve");
        MetricCatalogue.Register(metric);

        // Act
        var result = MetricCatalogue.Resolve(" TEST.Metrics.Catalogue-Resolve ");

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        result.Value.Should().BeSameAs(metric);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public void Resolve_ShouldFail_WhenNoCodeIsGiven(string? code)
    {
        // Act
        var result = MetricCatalogue.Resolve(code);

        // Assert
        result.Error.Should().Be(MetricErrors.MetricRequired);
    }

    [Fact]
    public void Resolve_ShouldFail_ForAnUnregisteredCode()
    {
        // Act
        var result = MetricCatalogue.Resolve("test.metrics.catalogue-missing");

        // Assert
        result.Error.Should().Be(MetricErrors.UnknownMetric("test.metrics.catalogue-missing"));
    }

    [Fact]
    public void Register_ShouldIgnoreTheSameDescriptorTwice_AndRefuseADifferentOneUnderItsCode()
    {
        // Arrange
        var metric = Metric("test.metrics.catalogue-conflict");
        MetricCatalogue.Register(metric);

        // Act
        var again = () => MetricCatalogue.Register(metric);
        var other = () => MetricCatalogue.Register(Metric("TEST.metrics.catalogue-conflict"));

        // Assert
        again.Should().NotThrow();
        other.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Register_ShouldRefuse_ASecondMetricAtOnePositionOfAMethodologysDefaultSet()
    {
        // Arrange
        MetricCatalogue.Register(Metric("test.metrics.catalogue-position-a", teamRules: new TeamMetricRule(Methodology.Kanban, DefaultPosition: 1001)));

        // Act
        var sameMethodology = () => MetricCatalogue.Register(
            Metric("test.metrics.catalogue-position-b", teamRules: new TeamMetricRule(Methodology.Kanban, RequiresCadence: true, DefaultPosition: 1001)));
        var otherMethodology = () => MetricCatalogue.Register(
            Metric("test.metrics.catalogue-position-c", teamRules: new TeamMetricRule(Methodology.Scrum, DefaultPosition: 1001)));

        // Assert
        sameMethodology.Should().Throw<InvalidOperationException>();
        otherMethodology.Should().NotThrow();
        MetricCatalogue.Resolve("test.metrics.catalogue-position-b").IsFailure.Should().BeTrue();
    }

    [Fact]
    public void For_ShouldListOnlyTheMetricsForTheSubjectType_ByName()
    {
        // Arrange
        const string subjectType = "test.metrics.catalogue-for";
        var later = Metric("test.metrics.catalogue-for-b", "Zebra count", subjectType);
        var earlier = Metric("test.metrics.catalogue-for-a", "aardvark count", subjectType);
        var elsewhere = Metric("test.metrics.catalogue-for-c", "Elsewhere count", "test.metrics.catalogue-other");
        MetricCatalogue.Register(later, earlier, elsewhere);

        // Act
        var metrics = MetricCatalogue.For(subjectType);

        // Assert
        metrics.Should().Equal(earlier, later);
    }

    [Fact]
    public void For_ShouldIncludeTheMetricsKpisAreComputedFrom()
    {
        // Arrange
        const string subjectType = "test.metrics.catalogue-for-kpis";
        var kpi = new KpiMetricDescriptor(
            new MetricDescriptor("test.metrics.catalogue-for-kpi", "Kpi count", "Widgets made.", KpiMetricKind.Count, MetricUnit.Fixed("widgets"), [subjectType]),
            KpiTargetDirection.Increase,
            [KpiWindowKind.Rolling],
            KpiMeasurementWindow.Rolling(30, KpiRollingUnit.Days));
        var pageOnly = Metric("test.metrics.catalogue-for-page", "Page count", subjectType);
        KpiMetrics.Register(kpi);
        MetricCatalogue.Register(pageOnly);

        // Act
        var metrics = MetricCatalogue.For(subjectType);

        // Assert
        metrics.Should().Equal(kpi.Metric, pageOnly);
    }

    [Fact]
    public void DefaultTeamSet_ShouldListTheMethodologysDefaults_ByPosition_LeavingOutThoseNeedingACadenceItLacks()
    {
        // Arrange
        var third = Metric("test.metrics.catalogue-set-c", "A third", teamRules: new TeamMetricRule(Methodology.Kanban, DefaultPosition: 2003));
        var first = Metric("test.metrics.catalogue-set-a", "Z first", teamRules: new TeamMetricRule(Methodology.Kanban, DefaultPosition: 2001));
        var cadenced = Metric("test.metrics.catalogue-set-b", "M cadenced", teamRules: new TeamMetricRule(Methodology.Kanban, RequiresCadence: true, DefaultPosition: 2002));
        var notDefault = Metric("test.metrics.catalogue-set-d", "Not default", teamRules: new TeamMetricRule(Methodology.Kanban));
        var scrumOnly = Metric("test.metrics.catalogue-set-e", "Scrum only", teamRules: new TeamMetricRule(Methodology.Scrum, DefaultPosition: 2004));
        MetricCatalogue.Register(third, first, cadenced, notDefault, scrumOnly);
        string[] ours = [first.Code, cadenced.Code, third.Code, notDefault.Code, scrumOnly.Code];

        // Act
        var withCadence = MetricCatalogue.DefaultTeamSet(Methodology.Kanban, hasCadence: true).Where(m => ours.Contains(m.Code));
        var withoutCadence = MetricCatalogue.DefaultTeamSet(Methodology.Kanban, hasCadence: false).Where(m => ours.Contains(m.Code));

        // Assert
        withCadence.Should().Equal(first, cadenced, third);
        withoutCadence.Should().Equal(first, third);
    }
}
