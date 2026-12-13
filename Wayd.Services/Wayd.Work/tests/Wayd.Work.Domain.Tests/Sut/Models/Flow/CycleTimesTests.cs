using NodaTime;
using Wayd.Common.Domain.Kpis;
using Wayd.Work.Domain.Models.Flow;

namespace Wayd.Work.Domain.Tests.Sut.Models.Flow;

public class CycleTimesTests
{
    private static readonly Instant _activated = Instant.FromUtc(2026, 3, 2, 9, 0);

    [Fact]
    public void Days_MeasuresFromActivatedToDone()
    {
        // Arrange
        var done = _activated + Duration.FromHours(36);

        // Act
        var days = CycleTimes.Days(_activated, done);

        // Assert
        days.Should().Be(1.5);
    }

    [Fact]
    public void Days_IsNullWhenDoneAsActivated()
    {
        // Arrange — an item that skipped Active is stamped activated when done

        // Act
        var days = CycleTimes.Days(_activated, _activated);

        // Assert
        days.Should().BeNull();
    }

    [Fact]
    public void Days_IsNullWhenDoneBeforeActivated()
    {
        // Arrange
        var done = _activated - Duration.FromDays(1);

        // Act
        var days = CycleTimes.Days(_activated, done);

        // Assert
        days.Should().BeNull();
    }

    [Fact]
    public void Days_IsNullWithoutBothTimestamps()
    {
        // Arrange

        // Act
        var neverActivated = CycleTimes.Days(null, _activated);
        var notDone = CycleTimes.Days(_activated, null);

        // Assert
        neverActivated.Should().BeNull();
        notDone.Should().BeNull();
    }

    [Theory]
    [InlineData(new[] { 5.0, 1.0, 3.0 }, 3.0)]
    [InlineData(new[] { 8.0, 2.0, 4.0, 6.0 }, 5.0)]
    [InlineData(new[] { 7.0 }, 7.0)]
    public void Median_IsTheMiddleValueOrTheMeanOfTheMiddleTwo(double[] days, double expected)
    {
        // Arrange

        // Act
        var median = CycleTimes.Median(days);

        // Assert
        median.Should().Be(expected);
    }

    [Theory]
    [InlineData(60, KpiOutlierMethod.Balanced, new[] { 2.0, 3, 4 })]
    [InlineData(80, KpiOutlierMethod.Balanced, new[] { 1.0, 2, 3, 4, 100 })]
    [InlineData(60, KpiOutlierMethod.Forecasting, new[] { 1.0, 2, 3 })]
    [InlineData(80, KpiOutlierMethod.Forecasting, new[] { 1.0, 2, 3, 4 })]
    [InlineData(81, KpiOutlierMethod.Forecasting, new[] { 1.0, 2, 3, 4, 100 })]
    [InlineData(100, KpiOutlierMethod.Forecasting, new[] { 1.0, 2, 3, 4, 100 })]
    public void Trim_KeepsWhatTheCycleTimeReportKeeps(int percentile, KpiOutlierMethod method, double[] expected)
    {
        // Arrange — the cases cycle-time-report.filtering.test.ts holds the report to
        double[] days = [100, 3, 1, 4, 2];

        // Act
        var kept = CycleTimes.Trim(days, percentile, method);

        // Assert
        kept.Should().Equal(expected);
    }

    [Fact]
    public void Trim_Balanced_TrimsOneFromEachEnd_OfTenItemsAt80Percent()
    {
        // Arrange — (1 - 0.8) / 2 * 10 is just under 1 in floating point
        var days = Enumerable.Range(1, 10).Select(d => (double)d);

        // Act
        var kept = CycleTimes.Trim(days, 80, KpiOutlierMethod.Balanced);

        // Assert
        kept.Should().Equal(2, 3, 4, 5, 6, 7, 8, 9);
    }

    [Fact]
    public void Trim_KeepsAtLeastOneItem()
    {
        // Arrange
        double[] days = [1, 2, 3];

        // Act
        var balanced = CycleTimes.Trim(days, 1, KpiOutlierMethod.Balanced);
        var forecasting = CycleTimes.Trim(days, 1, KpiOutlierMethod.Forecasting);

        // Assert
        balanced.Should().Equal(2);
        forecasting.Should().Equal(1);
    }

    [Theory]
    [InlineData(KpiSampleStatistic.Average, 22.0)]
    [InlineData(KpiSampleStatistic.Median, 3.0)]
    public void Sample_TakesTheStatisticTheSamplingNames(KpiSampleStatistic statistic, double expected)
    {
        // Arrange
        double[] days = [1, 2, 3, 4, 100];

        // Act
        var sample = CycleTimes.Sample(days, new KpiSampling(statistic, 100, KpiOutlierMethod.Balanced));

        // Assert
        sample.Should().Be((expected, 5));
    }

    [Fact]
    public void Sample_IsNullForNoValues()
    {
        // Arrange

        // Act
        var sample = CycleTimes.Sample([], KpiSampling.MedianOfAll);

        // Assert
        sample.Should().BeNull();
    }

    [Fact]
    public void Median_IsNullForNoValues()
    {
        // Arrange

        // Act
        var median = CycleTimes.Median([]);

        // Assert
        median.Should().BeNull();
    }
}
