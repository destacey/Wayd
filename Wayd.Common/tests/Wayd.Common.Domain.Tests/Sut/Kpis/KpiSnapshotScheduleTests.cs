using Wayd.Common.Domain.Kpis;

namespace Wayd.Common.Domain.Tests.Sut.Kpis;

public sealed class KpiSnapshotScheduleTests
{
    [Theory]
    [InlineData(2026, 3, 1, 2026, 3, 1)] // a Sunday is its own snapshot day
    [InlineData(2026, 3, 4, 2026, 3, 1)] // a Wednesday falls back to the Sunday before
    [InlineData(2026, 2, 28, 2026, 2, 22)] // a Saturday falls back six days
    public void LatestOnOrBefore_ShouldFindTheWeekday_OnAWeeklySchedule(int year, int month, int day, int expectedYear, int expectedMonth, int expectedDay)
    {
        // Arrange
        var schedule = KpiSnapshotSchedule.Weekly(IsoDayOfWeek.Sunday);

        // Act
        var latest = schedule.LatestOnOrBefore(new LocalDate(year, month, day));

        // Assert
        latest.Should().Be(new LocalDate(expectedYear, expectedMonth, expectedDay));
    }

    [Theory]
    [InlineData(2026, 3, 31, 2026, 3, 31)] // the last day is its own snapshot day
    [InlineData(2026, 3, 30, 2026, 2, 28)] // any other day falls back to the month before's last
    [InlineData(2028, 3, 15, 2028, 2, 29)] // a leap February ends on the 29th
    [InlineData(2026, 1, 10, 2025, 12, 31)] // across a year
    public void LatestOnOrBefore_ShouldFindTheMonthEnd_OnAMonthlySchedule(int year, int month, int day, int expectedYear, int expectedMonth, int expectedDay)
    {
        // Act
        var latest = KpiSnapshotSchedule.Monthly.LatestOnOrBefore(new LocalDate(year, month, day));

        // Assert
        latest.Should().Be(new LocalDate(expectedYear, expectedMonth, expectedDay));
    }

    [Fact]
    public void DaysBetween_ShouldListEverySnapshotDayInTheRange_EarliestFirst()
    {
        // Arrange — 16 February 2026 is a Monday
        var schedule = KpiSnapshotSchedule.Weekly(IsoDayOfWeek.Sunday);

        // Act
        var days = schedule.DaysBetween(new LocalDate(2026, 2, 16), new LocalDate(2026, 3, 15));

        // Assert
        days.Should().Equal(
            new LocalDate(2026, 2, 22),
            new LocalDate(2026, 3, 1),
            new LocalDate(2026, 3, 8),
            new LocalDate(2026, 3, 15));
    }

    [Fact]
    public void DaysBetween_ShouldIncludeBothEnds_WhenTheyAreSnapshotDays()
    {
        // Act
        var days = KpiSnapshotSchedule.Monthly.DaysBetween(new LocalDate(2026, 1, 31), new LocalDate(2026, 3, 31));

        // Assert
        days.Should().Equal(new LocalDate(2026, 1, 31), new LocalDate(2026, 2, 28), new LocalDate(2026, 3, 31));
    }

    [Fact]
    public void DaysBetween_ShouldBeEmpty_WhenNoSnapshotDayFallsInTheRange()
    {
        // Act
        var days = KpiSnapshotSchedule.Weekly(IsoDayOfWeek.Sunday).DaysBetween(new LocalDate(2026, 2, 16), new LocalDate(2026, 2, 21));

        // Assert
        days.Should().BeEmpty();
    }

    public static TheoryData<KpiSnapshotSchedule, string?> Schedules() => new()
    {
        { KpiSnapshotSchedule.Weekly(IsoDayOfWeek.Friday), null },
        { KpiSnapshotSchedule.Monthly, null },
        { new KpiSnapshotSchedule(KpiSnapshotFrequency.Weekly, null), KpiErrors.SnapshotWeekdayRequired },
        { new KpiSnapshotSchedule(KpiSnapshotFrequency.Weekly, IsoDayOfWeek.None), KpiErrors.SnapshotWeekdayRequired },
        { new KpiSnapshotSchedule(KpiSnapshotFrequency.Monthly, IsoDayOfWeek.Monday), KpiErrors.SnapshotWeekdayOnlyWeekly },
        { new KpiSnapshotSchedule((KpiSnapshotFrequency)99, null), "Unsupported snapshot frequency: 99." },
    };

    [Theory]
    [MemberData(nameof(Schedules))]
    public void Validate_ShouldAcceptOnlyAWeekdayOnAWeeklySchedule(KpiSnapshotSchedule schedule, string? expected)
    {
        // Act
        var error = schedule.Validate();

        // Assert
        error.Should().Be(expected);
    }
}
