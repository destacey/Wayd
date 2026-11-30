using Wayd.Common.Domain.Enums;
using Wayd.Common.Domain.Kpis;

namespace Wayd.Common.Domain.Tests.Sut.Kpis;

public sealed class KpiMetricsTests
{
    private static KpiMetricDescriptor Metric(string code, string name = "Widget lead time", string subjectType = "test.kpis.metrics-subject") => new(
        code,
        name,
        "Median days a widget waits.",
        "days",
        KpiTargetDirection.Decrease,
        KpiMetricKind.Duration,
        [subjectType],
        [KpiWindowKind.Rolling],
        KpiMeasurementWindow.Rolling(30, KpiRollingUnit.Days));

    [Fact]
    public void Resolve_ShouldFindARegisteredMetricWhateverTheCasingOrPadding()
    {
        // Arrange
        var metric = Metric("test.kpis.metrics-resolve");
        KpiMetrics.Register(metric);

        // Act
        var result = KpiMetrics.Resolve(" TEST.Kpis.Metrics-Resolve ");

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
    public void Register_ShouldIgnoreTheSameDescriptorTwice_AndRefuseADifferentOneUnderItsCode()
    {
        // Arrange
        var metric = Metric("test.kpis.metrics-conflict");
        KpiMetrics.Register(metric);

        // Act
        var again = () => KpiMetrics.Register(metric);
        var other = () => KpiMetrics.Register(Metric("TEST.kpis.metrics-conflict"));

        // Assert
        again.Should().NotThrow();
        other.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void For_ShouldListOnlyTheMetricsForTheSubjectType_ByName()
    {
        // Arrange
        const string subjectType = "test.kpis.metrics-for";
        var later = Metric("test.kpis.metrics-for-b", "Zebra time", subjectType);
        var earlier = Metric("test.kpis.metrics-for-a", "aardvark time", subjectType);
        var elsewhere = Metric("test.kpis.metrics-for-c", "Elsewhere time", "test.kpis.metrics-other");
        KpiMetrics.Register(later, earlier, elsewhere);

        // Act
        var metrics = KpiMetrics.For(subjectType);

        // Assert
        metrics.Should().Equal(earlier, later);
    }
}
