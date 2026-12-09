using Wayd.Planning.Domain.Interfaces;

namespace Wayd.Planning.Application.PlanningIntervals.Dtos;

/// <summary>A named stretch of calendar days, such as a planning interval iteration, with its first and last day.</summary>
public sealed record LocalScheduleDto
{
    /// <summary>The scheduled record's id, such as the iteration's.</summary>
    public Guid Id { get; set; }
    /// <summary>The scheduled record's numeric key, an alternate to its <c>id</c>.</summary>
    public int Key { get; set; }
    /// <summary>The scheduled record's name.</summary>
    public required string Name { get; set; }
    /// <summary>The first day of the schedule.</summary>
    public required LocalDate Start { get; set; }
    /// <summary>The last day of the schedule, included in it.</summary>
    public required LocalDate End { get; set; }

    public static LocalScheduleDto Create(ILocalSchedule schedule)
    {
        return new LocalScheduleDto
        {
            Id = schedule.Id,
            Key = schedule.Key,
            Name = schedule.Name,
            Start = schedule.DateRange.Start,
            End = schedule.DateRange.End
        };
    }
}
