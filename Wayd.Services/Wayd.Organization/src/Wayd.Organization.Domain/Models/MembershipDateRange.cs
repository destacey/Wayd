using Ardalis.GuardClauses;
using CSharpFunctionalExtensions;
using Wayd.Common.Interfaces;
using NodaTime;

namespace Wayd.Organization.Domain.Models;

public sealed class MembershipDateRange : ValueObject, IDateRange<LocalDate, LocalDate?>
{
    public MembershipDateRange(LocalDate start, LocalDate? end)
    {
        Start = Guard.Against.Null(start);
        End = end;

        if (End.HasValue && End < Start)
        {
            throw new ArgumentException("The start date must be on or before the end date.", nameof(LocalDateRange));
        }
    }

    /// <summary>The first day of the membership.</summary>
    public LocalDate Start { get; private set; }

    /// <summary>The last day of the membership, inclusive; null when it has no planned end.</summary>
    public LocalDate? End { get; private set; }

    /// <summary>Whether <paramref name="value"/> falls within the range, both ends inclusive.</summary>
    public bool Includes(LocalDate value)
    {
        return End is null
            ? Start <= value
            : (Start <= value) && (value <= End);
    }

    /// <summary>
    /// Whether <paramref name="range"/> lies wholly within this one. An open-ended range is within only another
    /// open-ended range.
    /// </summary>
    public bool Includes(MembershipDateRange range)
    {
        if (End is null)
        {
            return Start <= range.Start;
        }
        else if (range.End is null)
        {
            return false;
        }
        else
        {
            return (Start <= range.Start) && (range.End <= End);
        }
    }

    /// <summary>Whether the two ranges share at least one day.</summary>
    public bool Overlaps(MembershipDateRange range)
    {
        if (Includes(range) || range.Includes(this))
        {
            return true;
        }
        else if (End is null & range.End is null)
        {
            return true;
        }
        else if (End is null)
        {
            return Start <= range.End;
        }
        else if (range.End is null)
        {
            return range.Start <= End;
        }
        else
        {
            return (Start <= range.Start && range.Start <= End)
                || (Start <= range.End && range.End <= End);
        }
    }

    /// <summary>
    /// The days both ranges are in effect, or <c>null</c> when they share none. An open end stays open only
    /// when both ends are open.
    /// </summary>
    /// <param name="range">The other range.</param>
    public MembershipDateRange? Intersect(MembershipDateRange range)
    {
        var start = LocalDate.Max(Start, range.Start);
        LocalDate? end = (End, range.End) switch
        {
            (null, null) => null,
            (null, var other) => other,
            (var own, null) => own,
            (var own, var other) => LocalDate.Min(own.Value, other.Value),
        };

        return end.HasValue && end < start ? null : new MembershipDateRange(start, end);
    }

    /// <summary>Two ranges are equal when their start and end are.</summary>
    protected override IEnumerable<IComparable?> GetEqualityComponents()
    {
        yield return Start;
        yield return End;
    }
}
