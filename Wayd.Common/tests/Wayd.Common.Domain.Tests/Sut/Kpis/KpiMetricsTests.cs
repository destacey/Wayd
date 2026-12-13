using Wayd.Common.Domain.Enums;
using Wayd.Common.Domain.Kpis;
using Wayd.Common.Domain.Metrics;

namespace Wayd.Common.Domain.Tests.Sut.Kpis;

/// <summary>
/// The registries are process-wide, so each test registers codes of its own, held in static fields so that running
/// it again registers the same instances, which the registries accept.
/// </summary>
public sealed class KpiMetricsTests
{
    private const string Subject = "test.kpis.metrics-subject";

    private static MetricDescriptor Widget(string code, string name = "Widget lead time", string subjectType = Subject) => new(
        code, name, "Median days a widget waits.", KpiMetricKind.Duration, MetricUnit.Fixed("days"), [subjectType]);

    private static KpiMetricDescriptor Metric(MetricDescriptor metric) => new(
        metric, KpiTargetDirection.Decrease, [KpiWindowKind.Rolling], KpiMeasurementWindow.Rolling(30, KpiRollingUnit.Days));

    private static readonly KpiMetricDescriptor Resolvable = Metric(Widget("test.kpis.metrics-resolve"));
    private static readonly MetricDescriptor PageOnly = Widget("test.kpis.metrics-page-only", "Widgets in progress");
    private static readonly KpiMetricDescriptor Catalogued = Metric(Widget("test.kpis.metrics-catalogued"));
    private static readonly MetricDescriptor AlreadyCatalogued = Widget("test.kpis.metrics-catalogue-same");
    private static readonly KpiMetricDescriptor OverAlreadyCatalogued = Metric(AlreadyCatalogued);
    private static readonly MetricDescriptor CatalogueHolder = Widget("test.kpis.metrics-catalogue-conflict", "Widgets in progress");
    private static readonly KpiMetricDescriptor Conflicting = Metric(Widget("test.kpis.metrics-conflict"));
    private static readonly KpiMetricDescriptor BatchFirst = Metric(Widget("test.kpis.metrics-batch-a"));
    private static readonly KpiMetricDescriptor ForLater = Metric(Widget("test.kpis.metrics-for-b", "Zebra time", "test.kpis.metrics-for"));
    private static readonly KpiMetricDescriptor ForEarlier = Metric(Widget("test.kpis.metrics-for-a", "aardvark time", "test.kpis.metrics-for"));
    private static readonly KpiMetricDescriptor ForElsewhere = Metric(Widget("test.kpis.metrics-for-c", "Elsewhere time", "test.kpis.metrics-other"));
    private static readonly MetricDescriptor ForPageOnly = Widget("test.kpis.metrics-for-d", "Middle count", "test.kpis.metrics-for");

    [Fact]
    public void Resolve_ShouldFindARegisteredMetricWhateverTheCasingOrPadding()
    {
        // Arrange
        KpiMetrics.Register(Resolvable);

        // Act
        var result = KpiMetrics.Resolve(" TEST.Kpis.Metrics-Resolve ");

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
        var result = KpiMetrics.Resolve(code);

        // Assert
        result.Error.Should().Be(KpiErrors.MetricRequired);
    }

    [Fact]
    public void Resolve_ShouldFail_ForAnUnregisteredCode()
    {
        // Act
        var result = KpiMetrics.Resolve("test.kpis.metrics-missing");

        // Assert
        result.Error.Should().Be(KpiErrors.UnknownMetric("test.kpis.metrics-missing"));
    }

    [Fact]
    public void Resolve_ShouldFail_ForAMetricInTheCatalogueThatNoKpiIsComputedFrom()
    {
        // Arrange
        MetricCatalogue.Register(PageOnly);

        // Act
        var result = KpiMetrics.Resolve(" TEST.kpis.metrics-page-only ");

        // Assert
        result.Error.Should().Be(KpiErrors.MetricNotComputableAsKpi("Widgets in progress"));
    }

    [Fact]
    public void Register_ShouldRegisterTheMetricInTheCatalogue()
    {
        // Act
        KpiMetrics.Register(Catalogued);

        // Assert
        MetricCatalogue.Resolve(Catalogued.Code).Value.Should().BeSameAs(Catalogued.Metric);
    }

    [Fact]
    public void Register_ShouldAcceptAMetricAlreadyInTheCatalogue()
    {
        // Arrange
        MetricCatalogue.Register(AlreadyCatalogued);

        // Act
        var register = () => KpiMetrics.Register(OverAlreadyCatalogued);

        // Assert
        register.Should().NotThrow();
        KpiMetrics.Resolve(AlreadyCatalogued.Code).Value.Should().BeSameAs(OverAlreadyCatalogued);
    }

    [Fact]
    public void Register_ShouldRefuse_AMetricWhoseCodeTheCatalogueHoldsForADifferentOne_RegisteringNeither()
    {
        // Arrange
        MetricCatalogue.Register(CatalogueHolder);

        // Act
        var register = () => KpiMetrics.Register(Metric(Widget(CatalogueHolder.Code)));

        // Assert
        register.Should().Throw<InvalidOperationException>();
        KpiMetrics.Resolve(CatalogueHolder.Code).Error.Should().Be(KpiErrors.MetricNotComputableAsKpi("Widgets in progress"));
    }

    [Fact]
    public void Register_ShouldIgnoreTheSameDescriptorTwice_AndRefuseADifferentOneUnderItsCode()
    {
        // Arrange
        KpiMetrics.Register(Conflicting);

        // Act
        var again = () => KpiMetrics.Register(Conflicting);
        var other = () => KpiMetrics.Register(Metric(Conflicting.Metric));

        // Assert
        again.Should().NotThrow();
        other.Should().Throw<InvalidOperationException>();
        KpiMetrics.Resolve(Conflicting.Code).Value.Should().BeSameAs(Conflicting);
    }

    [Fact]
    public void Register_ShouldRegisterNoneOfABatch_WhenOneOfItIsRefused()
    {
        // Act
        var register = () => KpiMetrics.Register(BatchFirst, Metric(BatchFirst.Metric));

        // Assert
        register.Should().Throw<InvalidOperationException>();
        KpiMetrics.Resolve(BatchFirst.Code).Error.Should().Be(KpiErrors.UnknownMetric(BatchFirst.Code));
    }

    [Fact]
    public void For_ShouldListOnlyTheKpiMetricsForTheSubjectType_ByName()
    {
        // Arrange
        KpiMetrics.Register(ForLater, ForEarlier, ForElsewhere);
        MetricCatalogue.Register(ForPageOnly);

        // Act
        var metrics = KpiMetrics.For("test.kpis.metrics-for");

        // Assert
        metrics.Should().Equal(ForEarlier, ForLater);
    }
}
