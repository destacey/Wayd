using NodaTime;

namespace Wayd.Common.Domain.Kpis;

/// <summary>
/// The days a metric-sourced KPI is measured as of: a chosen weekday every week, or the last day of every month.
/// </summary>
/// <remarks>
/// The schedule names the as-of days, not when the job runs. A snapshot is taken on the first run after its day is
/// over, and its value is the same whenever it is taken, so the job catches up on days a missed run left, within a
/// limit; older gaps are filled by a backfill.
/// </remarks>
/// <param name="Frequency">How often a measurement is taken.</param>
/// <param name="Weekday">The weekday a weekly measurement is taken as of; null for any other frequency.</param>
public sealed record KpiSnapshotSchedule(KpiSnapshotFrequency Frequency, IsoDayOfWeek? Weekday)
{
    /// <summary>The weekday a weekly schedule falls on when none is chosen: Sunday, the last day of an ISO week.</summary>
    public const IsoDayOfWeek DefaultWeekday = IsoDayOfWeek.Sunday;

    /// <summary>A measurement every week, as of <paramref name="weekday"/>.</summary>
    public static KpiSnapshotSchedule Weekly(IsoDayOfWeek weekday = DefaultWeekday) => new(KpiSnapshotFrequency.Weekly, weekday);

    /// <summary>A measurement every month, as of its last day.</summary>
    public static KpiSnapshotSchedule Monthly { get; } = new(KpiSnapshotFrequency.Monthly, null);

    /// <summary>Why this schedule cannot be held, or null when it can.</summary>
    public string? Validate()
    {
        if (!Enum.IsDefined(Frequency))
            return $"Unsupported snapshot frequency: {Frequency}.";

        if (Frequency == KpiSnapshotFrequency.Weekly)
        {
            if (Weekday is not { } weekday || weekday == IsoDayOfWeek.None || !Enum.IsDefined(weekday))
                return KpiErrors.SnapshotWeekdayRequired;
        }
        else if (Weekday is not null)
        {
            return KpiErrors.SnapshotWeekdayOnlyWeekly;
        }

        return null;
    }

    /// <summary>The latest as-of day on or before <paramref name="day"/>.</summary>
    public LocalDate LatestOnOrBefore(LocalDate day) =>
        Frequency switch
        {
            KpiSnapshotFrequency.Weekly => day.DayOfWeek == Weekday!.Value ? day : day.Previous(Weekday.Value),
            KpiSnapshotFrequency.Monthly => day == LastDayOfMonth(day) ? day : LastDayOfMonth(day.PlusMonths(-1)),
            _ => throw new ArgumentOutOfRangeException(nameof(Frequency), Frequency, "Unsupported snapshot frequency."),
        };

    /// <summary>Every as-of day from <paramref name="from"/> to <paramref name="to"/>, both inclusive, earliest first.</summary>
    public IReadOnlyList<LocalDate> DaysBetween(LocalDate from, LocalDate to)
    {
        var days = new List<LocalDate>();
        if (to < from)
            return days;

        for (var day = LatestOnOrBefore(to); day >= from; day = LatestOnOrBefore(day.PlusDays(-1)))
            days.Add(day);

        days.Reverse();
        return days;
    }

    private static LocalDate LastDayOfMonth(LocalDate day) =>
        new(day.Year, day.Month, day.Calendar.GetDaysInMonth(day.Year, day.Month));
}
