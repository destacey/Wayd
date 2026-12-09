using Ardalis.GuardClauses;
using CSharpFunctionalExtensions;
using Wayd.Common.Interfaces;
using NodaTime;

namespace Wayd.Common.Models;

/// <summary>
/// An inclusive range of calendar days with both ends set.
/// </summary>
public class LocalDateRange : ValueObject, IDateRange<LocalDate>
{
    public LocalDateRange(LocalDate start, LocalDate end)
    {
        Start = Guard.Against.Null(start);
        End = Guard.Against.Null(end);

        if (End < Start)
        {
            throw new ArgumentException("The start date must be on or before the end date.", nameof(LocalDateRange));
        }
    }

    /// <summary>
    /// The first day of the range, inclusive.
    /// </summary>
    public LocalDate Start { get; private set; }

    /// <summary>
    /// The last day of the range, inclusive.
    /// </summary>
    public LocalDate End { get; private set; }

    /// <summary>
    /// The number of days in the range, counting both ends.
    /// </summary>
    public int Days => Period.DaysBetween(Start, End) + 1;

    /// <summary>Whether <paramref name="value"/> falls within the range, both ends inclusive.</summary>
    public bool Includes(LocalDate value)
    {
        return (Start <= value) && (value <= End);
    }

    /// <summary>Whether the other range lies entirely within this one.</summary>
    public bool Includes(LocalDateRange otherRange)
    {
        return (Start <= otherRange.Start) && (otherRange.End <= End);
    }

    /// <summary>Whether the two ranges share at least one date.</summary>
    public bool Overlaps(LocalDateRange range)
    {
        return Includes(range)
            || range.Includes(this)
            || (range.Start <= Start && Start <= range.End && range.End <= End)
            || (Start <= range.Start && range.Start <= End && End <= range.End);
    }

    /// <summary>Whether the range ended before <paramref name="date"/>.</summary>
    public bool IsPastOn(LocalDate date)
    {
        return End < date;
    }

    /// <summary>Whether <paramref name="date"/> falls within the range, both ends inclusive.</summary>
    public bool IsActiveOn(LocalDate date)
    {
        return Includes(date);
    }

    /// <summary>Whether the range starts after <paramref name="date"/>.</summary>
    public bool IsFutureOn(LocalDate date)
    {
        return date < Start;
    }

    /// <summary>The values that decide equality: start and end.</summary>
    protected override IEnumerable<IComparable> GetEqualityComponents()
    {
        yield return Start;
        yield return End;
    }
}
