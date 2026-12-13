using Wayd.Common.Domain.Enums;
using Wayd.Common.Domain.Kpis;
using Wayd.Common.Domain.Metrics;

namespace Wayd.Common.Domain.Tests.Sut.Kpis;

public sealed class KpiMetricDescriptorTests
{
    private static MetricDescriptor Widget(MetricUnit? unit = null, KpiSampling? defaultSampling = null) => new(
        "test.kpis.descriptor",
        "Widget lead time",
        "Median days a widget waits.",
        KpiMetricKind.Duration,
        unit ?? MetricUnit.Fixed("days"),
        ["test.kpis.descriptor-subject"],
        defaultSampling: defaultSampling);

    private static KpiMetricDescriptor Metric(IReadOnlyCollection<KpiWindowKind> windows, KpiMeasurementWindow defaultWindow, MetricDescriptor? metric = null) => new(
        metric ?? Widget(),
        KpiTargetDirection.Decrease,
        windows,
        defaultWindow);

    [Fact]
    public void Constructor_ShouldTakeItsCodeNameUnitKindAndSamplingFromTheMetric()
    {
        // Arrange
        var widget = Widget(defaultSampling: KpiSampling.MedianOfAll);

        // Act
        var metric = Metric([KpiWindowKind.Rolling], KpiMeasurementWindow.Rolling(30, KpiRollingUnit.Days), widget);

        // Assert
        metric.Metric.Should().BeSameAs(widget);
        metric.Code.Should().Be("test.kpis.descriptor");
        metric.Name.Should().Be("Widget lead time");
        metric.Unit.Should().Be("days");
        metric.Kind.Should().Be(KpiMetricKind.Duration);
        metric.DefaultSampling.Should().Be(KpiSampling.MedianOfAll);
        metric.TakesSampling.Should().BeTrue();
        metric.Direction.Should().Be(KpiTargetDirection.Decrease);
    }

    public static TheoryData<MetricUnit> UnitsInSizing => new() { MetricUnit.Sizing, MetricUnit.SizingRatio };

    [Theory]
    [MemberData(nameof(UnitsInSizing))]
    public void Constructor_ShouldRefuse_AMetricComputedInTheTeamsSizingMethod(MetricUnit unit)
    {
        // Act
        var create = () => Metric([KpiWindowKind.Rolling], KpiMeasurementWindow.Rolling(30, KpiRollingUnit.Days), Widget(unit));

        // Assert
        create.Should().Throw<ArgumentException>().WithParameterName("metric");
    }

    [Fact]
    public void Unit_ShouldBeNull_ForAMetricWithNoUnit()
    {
        // Act
        var metric = Metric([KpiWindowKind.Rolling], KpiMeasurementWindow.Rolling(30, KpiRollingUnit.Days), Widget(MetricUnit.None));

        // Assert
        metric.Unit.Should().BeNull();
    }

    [Theory]
    [InlineData(KpiWindowKind.PerPeriod)]
    [InlineData(KpiWindowKind.PointInTime)]
    public void Constructor_ShouldRefuse_AWindowASnapshotCannotBeTakenOver(KpiWindowKind kind)
    {
        // Act
        var create = () => Metric([KpiWindowKind.Rolling, kind], KpiMeasurementWindow.Rolling(30, KpiRollingUnit.Days));

        // Assert
        create.Should().Throw<ArgumentException>().WithParameterName("supportedWindows");
    }

    [Fact]
    public void Constructor_ShouldRefuse_ADefaultWindowItDoesNotSupport()
    {
        // Act
        var create = () => Metric([KpiWindowKind.Rolling], KpiMeasurementWindow.Cumulative(new LocalDate(2026, 1, 1)));

        // Assert
        create.Should().Throw<ArgumentException>().WithParameterName("defaultWindow");
    }

    [Fact]
    public void Supports_ShouldAcceptOnlyTheWindowKindsItDeclares()
    {
        // Arrange
        var metric = Metric([KpiWindowKind.Rolling], KpiMeasurementWindow.Rolling(30, KpiRollingUnit.Days));

        // Act
        var rolling = metric.Supports(KpiMeasurementWindow.Rolling(90, KpiRollingUnit.Days));
        var cumulative = metric.Supports(KpiMeasurementWindow.Cumulative(new LocalDate(2026, 2, 16)));

        // Assert
        rolling.Should().BeTrue();
        cumulative.Should().BeFalse();
    }

    [Fact]
    public void AppliesTo_ShouldMatchItsMetricsSubjectTypesWhateverTheCasing()
    {
        // Arrange
        var metric = Metric([KpiWindowKind.Rolling], KpiMeasurementWindow.Rolling(30, KpiRollingUnit.Days));

        // Act
        var matches = metric.AppliesTo("TEST.kpis.descriptor-subject");
        var other = metric.AppliesTo("test.kpis.other");

        // Assert
        matches.Should().BeTrue();
        other.Should().BeFalse();
    }
}
