using Wayd.Common.Domain.Kpis;
using Wayd.Common.Domain.Metrics;

namespace Wayd.Common.Domain.Tests.Sut.Metrics;

public sealed class MetricChoiceTests
{
    private const string Subject = "test.metric-choices.widget";

    private static readonly MetricDescriptor Sampled = new(
        "test.metric-choices.cycle-time", "Cycle Time", "Days from start to done.", KpiMetricKind.Duration,
        MetricUnit.Fixed("days"), [Subject], defaultSampling: KpiSampling.AverageOfAll, window: MetricWindowSetting.Days(90));

    private static readonly MetricDescriptor Plain = new(
        "test.metric-choices.wip", "Work in Progress", "Items in progress now.", KpiMetricKind.Count,
        MetricUnit.Sizing, [Subject]);

    [Fact]
    public void Default_ShouldShowOnHome_AndReadWithTheMetricsDefaults()
    {
        // Act
        var choice = MetricChoice.Default(Sampled);

        // Assert
        choice.Should().Be(new MetricChoice(Sampled.Code, ShowOnHome: true, Window: null, Sampling: null));
    }

    [Fact]
    public void Validate_ShouldAcceptSettingsTheMetricTakes()
    {
        // Arrange
        var choice = new MetricChoice(Sampled.Code, false, new MetricWindow(30, MetricWindowUnit.Days),
            new KpiSampling(KpiSampleStatistic.Median, 85, KpiOutlierMethod.Forecasting));

        // Act
        var error = choice.Validate(Sampled);

        // Assert
        error.Should().BeNull();
    }

    [Theory]
    [InlineData(MetricWindowSetting.MinDays - 1, MetricWindowUnit.Days)]
    [InlineData(MetricWindowSetting.MaxDays + 1, MetricWindowUnit.Days)]
    [InlineData(5, MetricWindowUnit.Periods)]
    public void Validate_ShouldRefuseAWindowOutsideTheMetricsLimits(int length, MetricWindowUnit unit)
    {
        // Arrange
        var choice = new MetricChoice(Sampled.Code, Window: new MetricWindow(length, unit));

        // Act
        var error = choice.Validate(Sampled);

        // Assert
        error.Should().Be("Cycle Time's window must be from 7 to 365 days.");
    }

    [Fact]
    public void Validate_ShouldRefuseAWindow_ForAMetricWithNone()
    {
        // Arrange
        var choice = new MetricChoice(Plain.Code, Window: new MetricWindow(30, MetricWindowUnit.Days));

        // Act
        var error = choice.Validate(Plain);

        // Assert
        error.Should().Be("Work in Progress takes no window.");
    }

    [Fact]
    public void Validate_ShouldRefuseASampling_ForAMetricThatTakesNone()
    {
        // Arrange
        var choice = new MetricChoice(Plain.Code, Sampling: KpiSampling.MedianOfAll);

        // Act
        var error = choice.Validate(Plain);

        // Assert
        error.Should().Be("Work in Progress takes no sampling.");
    }

    [Fact]
    public void Validate_ShouldRefuseAnInvalidSampling()
    {
        // Arrange
        var choice = new MetricChoice(Sampled.Code, Sampling: new KpiSampling(KpiSampleStatistic.Median, 0, KpiOutlierMethod.Balanced));

        // Act
        var error = choice.Validate(Sampled);

        // Assert
        error.Should().Be(KpiErrors.SamplingPercentileOutOfRange);
    }
}
