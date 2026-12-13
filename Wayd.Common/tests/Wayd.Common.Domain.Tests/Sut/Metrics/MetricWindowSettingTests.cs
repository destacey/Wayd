using Wayd.Common.Domain.Metrics;
using Wayd.Common.Domain.Settings;

namespace Wayd.Common.Domain.Tests.Sut.Metrics;

public sealed class MetricWindowSettingTests
{
    [Fact]
    public void SprintWindow_ShouldDefaultToTheOrganizationsSprintWindow_InPeriods()
    {
        // Arrange
        var settings = new SprintMetricsSettings { SprintWindow = 5 };

        // Act
        var window = MetricWindowSetting.SprintWindow.Default(settings);

        // Assert
        window.Should().Be(new MetricWindow(5, MetricWindowUnit.Periods));
        MetricWindowSetting.SprintWindow.FollowsSprintWindow.Should().BeTrue();
    }

    [Fact]
    public void SprintWindow_ShouldAllowTheLengthsTheSprintWindowSettingAllows()
    {
        // Arrange
        var setting = MetricWindowSetting.SprintWindow;

        // Act
        var shortest = setting.Allows(new MetricWindow(SprintMetricsSettings.MinSprintWindow, MetricWindowUnit.Periods));
        var longest = setting.Allows(new MetricWindow(SprintMetricsSettings.MaxSprintWindow, MetricWindowUnit.Periods));
        var tooShort = setting.Allows(new MetricWindow(SprintMetricsSettings.MinSprintWindow - 1, MetricWindowUnit.Periods));
        var tooLong = setting.Allows(new MetricWindow(SprintMetricsSettings.MaxSprintWindow + 1, MetricWindowUnit.Periods));

        // Assert
        shortest.Should().BeTrue();
        longest.Should().BeTrue();
        tooShort.Should().BeFalse();
        tooLong.Should().BeFalse();
    }

    [Fact]
    public void Days_ShouldDefaultToItsOwnLength_WhateverTheSprintWindow()
    {
        // Arrange
        var setting = MetricWindowSetting.Days(90);

        // Act
        var window = setting.Default(new SprintMetricsSettings { SprintWindow = 5 });

        // Assert
        window.Should().Be(new MetricWindow(90, MetricWindowUnit.Days));
        setting.FollowsSprintWindow.Should().BeFalse();
    }

    [Theory]
    [InlineData(MetricWindowSetting.MinDays, true)]
    [InlineData(MetricWindowSetting.MaxDays, true)]
    [InlineData(MetricWindowSetting.MinDays - 1, false)]
    [InlineData(MetricWindowSetting.MaxDays + 1, false)]
    public void Days_ShouldAllowOnlyLengthsWithinItsLimits(int length, bool expected)
    {
        // Act
        var allowed = MetricWindowSetting.Days(14).Allows(new MetricWindow(length, MetricWindowUnit.Days));

        // Assert
        allowed.Should().Be(expected);
    }

    [Fact]
    public void Allows_ShouldRefuse_AWindowCountingSomethingElse()
    {
        // Act
        var allowed = MetricWindowSetting.Days(14).Allows(new MetricWindow(10, MetricWindowUnit.Periods));

        // Assert
        allowed.Should().BeFalse();
    }

    [Theory]
    [InlineData(MetricWindowSetting.MinDays - 1)]
    [InlineData(MetricWindowSetting.MaxDays + 1)]
    public void Days_ShouldRefuse_ADefaultOutsideItsLimits(int defaultDays)
    {
        // Act
        var create = () => MetricWindowSetting.Days(defaultDays);

        // Assert
        create.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("defaultDays");
    }
}
