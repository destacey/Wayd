using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Wayd.Organization.Application.HolidayCalendars.Dtos;

/// <summary>A day off in a holiday calendar.</summary>
public sealed record HolidayDto
{
    /// <summary>The holiday's id.</summary>
    [Required]
    public Guid Id { get; init; }

    /// <summary>The calendar date of the holiday.</summary>
    [Required]
    public LocalDate Date { get; init; }

    /// <summary>The holiday's name, such as New Year's Day.</summary>
    [Required]
    public required string Name { get; init; }
}
