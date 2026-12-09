using Ardalis.GuardClauses;
using CSharpFunctionalExtensions;
using Wayd.Common.Interfaces;
using NodaTime;

namespace Wayd.Common.Models;

/// <summary>
/// An inclusive range of moments with a required start and an optional end; a null end means open-ended.
/// </summary>
public class FlexibleInstantRange : ValueObject, IDateRange<Instant, Instant?>
{
    public FlexibleInstantRange(Instant start, Instant? end = null)
    {
        Start = Guard.Against.Null(start);
        End = end;

        if (End.HasValue && End < Start)
        {
            throw new ArgumentException("The start date must be on or before the end date.", nameof(FlexibleInstantRange));
        }
    }

    /// <summary>
    /// The moment the range starts, inclusive.
    /// </summary>
    public Instant Start { get; private set; }

    /// <summary>
    /// The moment the range ends, inclusive, or null when the range has no end.
    /// </summary>
    public Instant? End { get; private set; }

    /// <summary>
    /// <see cref="End"/>, or <see cref="Instant.MaxValue"/> for an open-ended range.
    /// </summary>
    public Instant EffectiveEnd => End ?? Instant.MaxValue;

    /// <summary>
    /// The whole days between start and <see cref="EffectiveEnd"/>, plus one.
    /// </summary>
    public int Days => (EffectiveEnd - Start).Days + 1;

    /// <summary>Whether <paramref name="value"/> falls within the range, both ends inclusive.</summary>
    public bool Includes(Instant value)
    {
        return Start <= value && value <= EffectiveEnd;
    }

    /// <summary>Whether the other range lies entirely within this one.</summary>
    public bool Includes(FlexibleInstantRange range)
    {
        return (Start <= range.Start) && (range.EffectiveEnd <= EffectiveEnd);
    }

    /// <summary>Whether the two ranges share at least one moment.</summary>
    public bool Overlaps(FlexibleInstantRange range)
    {
        return Includes(range)
            || range.Includes(this)
            || (range.Start <= Start && Start <= range.EffectiveEnd && range.EffectiveEnd <= EffectiveEnd)
            || (Start <= range.Start && range.Start <= EffectiveEnd && EffectiveEnd <= range.EffectiveEnd);
    }

    /// <summary>Whether the range ended before <paramref name="date"/>.</summary>
    public bool IsPastOn(Instant date)
    {
        return EffectiveEnd < date;
    }

    /// <summary>Whether <paramref name="date"/> falls within the range, both ends inclusive.</summary>
    public bool IsActiveOn(Instant date)
    {
        return Includes(date);
    }

    /// <summary>Whether the range starts after <paramref name="date"/>.</summary>
    public bool IsFutureOn(Instant date)
    {
        return date < Start;
    }

    /// <summary>The values that decide equality: start and effective end.</summary>
    protected override IEnumerable<IComparable> GetEqualityComponents()
    {
        yield return Start;
        yield return EffectiveEnd;
    }
}
