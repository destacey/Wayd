using System.ComponentModel.DataAnnotations;

namespace Wayd.Organization.Application.HolidayCalendars.Dtos;

/// <summary>A holiday calendar in a list.</summary>
public sealed record HolidayCalendarListDto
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

    /// <summary>How many holidays the calendar holds, across all years.</summary>
    [Required]
    public int HolidayCount { get; init; }

    /// <summary>Whether this is the system default, used by every team operating model that names no calendar.</summary>
    [Required]
    public bool IsDefault { get; init; }
}
