using NodaTime;
using Wayd.Common.Application.Dtos;
using Wayd.Common.Application.Models;
using Wayd.Common.Domain.Enums.Organization;

namespace Wayd.Organization.Application.EmployeeCapacities.Dtos;

/// <summary>
/// When an employee is away from every team they are allocated to, the holidays they take, and how long their
/// working day is.
/// </summary>
public sealed record EmployeeTimeAwayDto
{
    /// <summary>
    /// Whether the caller may record, change and remove this employee's time away: the employee, anyone they
    /// report up to, and a holder of the Manage Employee Time Away permission. False through a read-only token, which still receives each
    /// stretch's reason when the caller could otherwise manage it; for everyone else the reason is left out.
    /// </summary>
    public required bool CanManage { get; set; }

    /// <summary>
    /// How many hours the employee's working day has, their own or else the system's, so a share of their day can
    /// be read and entered in hours: 25% of an 8-hour day is 2 hours, of a 4-hour day 1 hour.
    /// </summary>
    public required decimal WorkingDayHours { get; set; }

    /// <summary>The hours of the employee's own working day, or null when they have the system's.</summary>
    public decimal? OwnWorkingDayHours { get; set; }

    /// <summary>How many hours the system's working day has, from the scheduling settings.</summary>
    public required decimal SystemWorkingDayHours { get; set; }

    /// <summary>
    /// The holiday calendar the employee follows instead of the system default, or null when they follow the
    /// system default.
    /// </summary>
    public NavigationDto? HolidayCalendar { get; set; }

    /// <summary>The stretches of time away, in date order.</summary>
    public required List<EmployeeTimeAwayEntryDto> Entries { get; set; }
}

/// <summary>A stretch of days an employee is away for all or part of each day.</summary>
public sealed record EmployeeTimeAwayEntryDto
{
    /// <summary>The id of the stretch, which the change and remove requests take.</summary>
    public required Guid Id { get; set; }

    /// <summary>The first day away.</summary>
    public required LocalDate Start { get; set; }

    /// <summary>The last day away.</summary>
    public required LocalDate End { get; set; }

    /// <summary>The share of each day the employee is away, from 1 to 100.</summary>
    public required int PercentAway { get; set; }

    /// <summary>
    /// Why the employee is away. Null unless the caller is the employee, someone they report up to, or a holder
    /// of the Manage Employee Time Away permission.
    /// </summary>
    public TimeAwayReason? Reason { get; set; }
}

/// <summary>A reason for time away, with the code a stretch of time away carries and the requests accept.</summary>
public sealed record TimeAwayReasonDto : CommonEnumDto<TimeAwayReason>;
