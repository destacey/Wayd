using System.ComponentModel.DataAnnotations;

namespace Wayd.Organization.Application.HolidayCalendars.Dtos;

/// <summary>A holiday calendar with its holidays.</summary>
public sealed record HolidayCalendarDetailsDto
{
    /// <summary>The holiday calendar's id.</summary>
    [Required]
    public Guid Id { get; init; }

    /// <summary>The holiday calendar's numeric key, an alternate identifier.</summary>
    [Required]
    public int Key { get; init; }

    /// <summary>The calendar's display name.</summary>
    [Required]
    public required string Name { get; init; }

    /// <summary>What the calendar covers, or null when none was given.</summary>
    public string? Description { get; init; }

    /// <summary>Whether this is the system default, used by every team operating model that names no calendar.</summary>
    [Required]
    public bool IsDefault { get; init; }

    /// <summary>How many team operating models name this calendar. A calendar in use cannot be deleted.</summary>
    [Required]
    public int OperatingModelCount { get; init; }

    /// <summary>How many employees follow this calendar instead of the system default. A calendar in use cannot be deleted.</summary>
    [Required]
    public int EmployeeCount { get; init; }

    /// <summary>The holidays, in date order.</summary>
    [Required]
    public required IReadOnlyList<HolidayDto> Holidays { get; init; }
}
