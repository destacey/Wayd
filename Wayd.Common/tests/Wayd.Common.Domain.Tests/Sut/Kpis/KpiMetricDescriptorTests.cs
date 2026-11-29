using Wayd.Common.Domain.Enums;
using Wayd.Common.Domain.Kpis;

namespace Wayd.Common.Domain.Tests.Sut.Kpis;

public sealed class KpiMetricDescriptorTests
{
    private static KpiMetricDescriptor Metric(IReadOnlyCollection<KpiWindowKind> windows, KpiMeasurementWindow defaultWindow) => new(
        " test.kpis.descriptor ",
        "Widget lead time",
        "Median days a widget waits.",
        " days ",
        KpiTargetDirection.Decrease,
        KpiMetricKind.Duration,
        ["test.kpis.descriptor-subject"],
        windows,
        defaultWindow);

    [Fact]
    public void Constructor_ShouldTrimItsCodeAndUnit()
    {
        // Act
        var metric = Metric([KpiWindowKind.Rolling], KpiMeasurementWindow.Rolling(30, KpiRollingUnit.Days));

        // Assert
        metric.Code.Should().Be("test.kpis.descriptor");
        metric.Unit.Should().Be("days");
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
    public void AppliesTo_ShouldMatchItsSubjectTypesWhateverTheCasing()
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
