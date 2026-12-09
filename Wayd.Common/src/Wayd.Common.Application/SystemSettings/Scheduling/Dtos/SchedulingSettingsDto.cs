using Wayd.Common.Application.Dtos;

namespace Wayd.Common.Application.SystemSettings.Scheduling.Dtos;

/// <summary>
/// Organization-wide scheduling defaults: working week, working day length, holiday calendar and sprint commitment
/// timing. Returned by the get scheduling settings endpoint.
/// </summary>
public sealed record SchedulingSettingsDto
{
    /// <summary>
    /// Default number of days after a sprint's planned start that its commitment is taken when the team does not start
    /// it, from 0 to 14; 1 is the end of the first planned day.
    /// </summary>
    public int DefaultCommitmentGraceDays { get; init; }

    /// <summary>The days of the week new team operating models work, Monday first.</summary>
    public required IReadOnlyList<IsoDayOfWeek> DefaultWorkingDays { get; init; }

    /// <summary>
    /// The holiday calendar of every team operating model that has none of its own, or null for none. Carries its
    /// name, so someone who may view the settings but not list the calendars still sees which it is.
    /// </summary>
    public NavigationDto? DefaultHolidayCalendar { get; init; }

    /// <summary>How many hours a working day has, which time away entered in hours is a share of.</summary>
    public decimal WorkingDayHours { get; init; }
}
