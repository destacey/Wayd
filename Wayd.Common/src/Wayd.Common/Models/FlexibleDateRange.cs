using Ardalis.GuardClauses;
using CSharpFunctionalExtensions;
using Wayd.Common.Interfaces;
using NodaTime;

namespace Wayd.Common.Models;

/// <summary>
/// An inclusive range of calendar days with a required start and an optional end; a null end means open-ended.
/// </summary>
public class FlexibleDateRange : ValueObject, IDateRange<LocalDate, LocalDate?>
{
    public FlexibleDateRange(LocalDate start, LocalDate? end = null)
    {
        Start = Guard.Against.Null(start);
        End = end;

        if (End.HasValue && End < Start)
        {
            throw new ArgumentException("The start date must be on or before the end date.", nameof(LocalDateRange));
        }
    }

    /// <summary>
    /// The first day of the range, inclusive.
    /// </summary>
    public LocalDate Start { get; private set; }

    /// <summary>
    /// The last day of the range, inclusive, or null when the range has no end.
    /// </summary>
    public LocalDate? End { get; private set; }

    /// <summary>
    /// <see cref="End"/>, or <see cref="LocalDate.MaxIsoValue"/> for an open-ended range.
    /// </summary>
    public LocalDate EffectiveEnd => End ?? LocalDate.MaxIsoValue;

    /// <summary>
    /// The number of days in the range, counting both ends; measured to <see cref="EffectiveEnd"/> when open-ended.
    /// </summary>
    public int Days => Period.DaysBetween(Start, EffectiveEnd) + 1;

    /// <summary>Whether <paramref name="value"/> falls within the range, both ends inclusive.</summary>
    public bool Includes(LocalDate value)
    {
        return Start <= value && value <= EffectiveEnd;
    }

    /// <summary>Whether the other range lies entirely within this one.</summary>
    public bool Includes(LocalDateRange otherRange)
    {
        return (Start <= otherRange.Start) && (otherRange.End <= EffectiveEnd);
    }

    /// <summary>Whether the other range lies entirely within this one.</summary>
    public bool Includes(FlexibleDateRange otherRange)
    {
        return Includes(otherRange.ToLocalDateRange());
    }

    /// <summary>Whether the two ranges share at least one date.</summary>
    public bool Overlaps(LocalDateRange range)
    {
        return Includes(range)
            || range.Includes(this.ToLocalDateRange())
            || (range.Start <= Start && Start <= range.End && range.End <= EffectiveEnd)
            || (Start <= range.Start && range.Start <= EffectiveEnd && EffectiveEnd <= range.End);
    }

    /// <summary>Whether the range ended before <paramref name="date"/>.</summary>
    public bool IsPastOn(LocalDate date)
    {
        return EffectiveEnd < date;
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

    /// <summary>The values that decide equality: start and effective end.</summary>
    protected override IEnumerable<IComparable> GetEqualityComponents()
    {
        yield return Start;
        yield return EffectiveEnd;
    }

    /// <summary>
    /// Converts to a <see cref="LocalDateRange"/> ending at <see cref="EffectiveEnd"/>.
    /// </summary>
    public LocalDateRange ToLocalDateRange()
    {
        return new LocalDateRange(Start, EffectiveEnd);
    }
}
