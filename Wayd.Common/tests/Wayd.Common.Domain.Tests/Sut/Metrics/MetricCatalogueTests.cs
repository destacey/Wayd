using Wayd.Common.Domain.Enums;
using Wayd.Common.Domain.Enums.Organization;
using Wayd.Common.Domain.Kpis;
using Wayd.Common.Domain.Metrics;

namespace Wayd.Common.Domain.Tests.Sut.Metrics;

/// <summary>
/// The catalogue is process-wide, so each test registers codes of its own and default positions no other test uses.
/// What a test registers is held in a static field, so running it again registers the same instances, which the
/// catalogue accepts.
/// </summary>
public sealed class MetricCatalogueTests
{
    private const string Subject = "test.metrics.catalogue-subject";

    private static MetricDescriptor Metric(string code, string name = "Widget count", string subjectType = Subject) => new(
        code, name, "Widgets made.", KpiMetricKind.Count, MetricUnit.Sizing, [subjectType]);

    private static MetricDescriptor TeamMetric(string code, string name, params TeamMetricRule[] teamRules) => new(
        code, name, "Widgets made.", KpiMetricKind.Count, MetricUnit.Sizing, [TeamMetricRule.SubjectType], teamRules);

    private static readonly MetricDescriptor Resolvable = Metric("test.metrics.catalogue-resolve");
    private static readonly MetricDescriptor Conflicting = Metric("test.metrics.catalogue-conflict");
    private static readonly MetricDescriptor PositionHolder =
        TeamMetric("test.metrics.catalogue-position-a", "Holder", new TeamMetricRule(Methodology.Kanban, DefaultPosition: 1001));
    private static readonly MetricDescriptor OtherMethodology =
        TeamMetric("test.metrics.catalogue-position-c", "Other", new TeamMetricRule(Methodology.Scrum, DefaultPosition: 1001));
    private static readonly MetricDescriptor BatchFirst =
        TeamMetric("test.metrics.catalogue-batch-a", "Batch first", new TeamMetricRule(Methodology.Scrum, DefaultPosition: 3001));
    private static readonly MetricDescriptor BatchSecond =
        TeamMetric("test.metrics.catalogue-batch-b", "Batch second", new TeamMetricRule(Methodology.Scrum, DefaultPosition: 3001));
    private static readonly MetricDescriptor AllLater = Metric("test.metrics.catalogue-all-b", "zz all later", "test.metrics.catalogue-all-one");
    private static readonly MetricDescriptor AllEarlier = Metric("test.metrics.catalogue-all-a", "ZZ all earlier", "test.metrics.catalogue-all-two");
    private static readonly MetricDescriptor ForLater = Metric("test.metrics.catalogue-for-b", "Zebra count", "test.metrics.catalogue-for");
    private static readonly MetricDescriptor ForEarlier = Metric("test.metrics.catalogue-for-a", "aardvark count", "test.metrics.catalogue-for");
    private static readonly MetricDescriptor ForElsewhere = Metric("test.metrics.catalogue-for-c", "Elsewhere count", "test.metrics.catalogue-other");
    private static readonly KpiMetricDescriptor ForKpi = new(
        new MetricDescriptor("test.metrics.catalogue-for-kpi", "Kpi count", "Widgets made.", KpiMetricKind.Count, MetricUnit.Fixed("widgets"), ["test.metrics.catalogue-for-kpis"]),
        KpiTargetDirection.Increase,
        [KpiWindowKind.Rolling],
        KpiMeasurementWindow.Rolling(30, KpiRollingUnit.Days));
    private static readonly MetricDescriptor ForPageOnly = Metric("test.metrics.catalogue-for-page", "Page count", "test.metrics.catalogue-for-kpis");
    private static readonly MetricDescriptor SetThird =
        TeamMetric("test.metrics.catalogue-set-c", "A third", new TeamMetricRule(Methodology.Kanban, DefaultPosition: 2003));
    private static readonly MetricDescriptor SetFirst =
        TeamMetric("test.metrics.catalogue-set-a", "Z first", new TeamMetricRule(Methodology.Kanban, DefaultPosition: 2001));
    private static readonly MetricDescriptor SetCadenced =
        TeamMetric("test.metrics.catalogue-set-b", "M cadenced", new TeamMetricRule(Methodology.Kanban, RequiresCadence: true, DefaultPosition: 2002));
    private static readonly MetricDescriptor SetNotDefault =
        TeamMetric("test.metrics.catalogue-set-d", "Not default", new TeamMetricRule(Methodology.Kanban));
    private static readonly MetricDescriptor SetScrumOnly =
        TeamMetric("test.metrics.catalogue-set-e", "Scrum only", new TeamMetricRule(Methodology.Scrum, DefaultPosition: 2004));

    [Fact]
    public void Resolve_ShouldFindARegisteredMetricWhateverTheCasingOrPadding()
    {
        // Arrange
        MetricCatalogue.Register(Resolvable);

        // Act
        var result = MetricCatalogue.Resolve(" TEST.Metrics.Catalogue-Resolve ");

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        result.Value.Should().BeSameAs(Resolvable);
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
        MetricCatalogue.Register(Conflicting);

        // Act
        var again = () => MetricCatalogue.Register(Conflicting);
        var other = () => MetricCatalogue.Register(Metric("TEST.metrics.catalogue-conflict"));

        // Assert
        again.Should().NotThrow();
        other.Should().Throw<InvalidOperationException>();
        MetricCatalogue.Resolve(Conflicting.Code).Value.Should().BeSameAs(Conflicting);
    }

    [Fact]
    public void Register_ShouldRefuse_ASecondMetricAtOnePositionOfAMethodologysDefaultSet()
    {
        // Arrange
        MetricCatalogue.Register(PositionHolder);

        // Act
        var sameMethodology = () => MetricCatalogue.Register(
            TeamMetric("test.metrics.catalogue-position-b", "Same", new TeamMetricRule(Methodology.Kanban, RequiresCadence: true, DefaultPosition: 1001)));
        var otherMethodology = () => MetricCatalogue.Register(OtherMethodology);

        // Assert
        sameMethodology.Should().Throw<InvalidOperationException>();
        otherMethodology.Should().NotThrow();
        MetricCatalogue.Resolve("test.metrics.catalogue-position-b").IsFailure.Should().BeTrue();
    }

    [Fact]
    public void Register_ShouldRegisterNoneOfABatch_WhenOneOfItIsRefused()
    {
        // Act
        var register = () => MetricCatalogue.Register(BatchFirst, BatchSecond);

        // Assert
        register.Should().Throw<InvalidOperationException>();
        MetricCatalogue.Resolve(BatchFirst.Code).IsFailure.Should().BeTrue();
        MetricCatalogue.Resolve(BatchSecond.Code).IsFailure.Should().BeTrue();
    }

    [Fact]
    public void All_ShouldListEveryRegisteredMetric_ByName()
    {
        // Arrange
        MetricCatalogue.Register(AllLater, AllEarlier);

        // Act
        var all = MetricCatalogue.All.Where(m => m == AllLater || m == AllEarlier);

        // Assert
        all.Should().Equal(AllEarlier, AllLater);
    }

    [Fact]
    public void For_ShouldListOnlyTheMetricsForTheSubjectType_ByName()
    {
        // Arrange
        MetricCatalogue.Register(ForLater, ForEarlier, ForElsewhere);

        // Act
        var metrics = MetricCatalogue.For("test.metrics.catalogue-for");

        // Assert
        metrics.Should().Equal(ForEarlier, ForLater);
    }

    [Fact]
    public void For_ShouldIncludeTheMetricsKpisAreComputedFrom()
    {
        // Arrange
        KpiMetrics.Register(ForKpi);
        MetricCatalogue.Register(ForPageOnly);

        // Act
        var metrics = MetricCatalogue.For("test.metrics.catalogue-for-kpis");

        // Assert
        metrics.Should().Equal(ForKpi.Metric, ForPageOnly);
    }

    [Fact]
    public void DefaultTeamSet_ShouldListTheMethodologysDefaults_ByPosition_LeavingOutThoseNeedingACadenceItLacks()
    {
        // Arrange
        MetricCatalogue.Register(SetThird, SetFirst, SetCadenced, SetNotDefault, SetScrumOnly);
        MetricDescriptor[] ours = [SetFirst, SetCadenced, SetThird, SetNotDefault, SetScrumOnly];

        // Act
        var withCadence = MetricCatalogue.DefaultTeamSet(Methodology.Kanban, hasCadence: true).Where(ours.Contains);
        var withoutCadence = MetricCatalogue.DefaultTeamSet(Methodology.Kanban, hasCadence: false).Where(ours.Contains);

        // Assert
        withCadence.Should().Equal(SetFirst, SetCadenced, SetThird);
        withoutCadence.Should().Equal(SetFirst, SetThird);
    }
}
