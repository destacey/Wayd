using Ardalis.GuardClauses;
using Wayd.Organization.Domain.Enums;
using NodaTime;

namespace Wayd.Organization.Domain.Models;

public abstract class BaseMembership : BaseSoftDeletableEntity
{
    private MembershipDateRange _dateRange = default!;

    /// <summary>The id of the member side: the child team or team of teams.</summary>
    public Guid SourceId { get; protected init; }

    /// <summary>The id of the parent team of teams.</summary>
    public Guid TargetId { get; protected init; }

    /// <summary>The days the membership is in effect; an open end means no planned end. Never null.</summary>
    public MembershipDateRange DateRange
    {
        get => _dateRange;
        protected set => _dateRange = Guard.Against.Null(value, nameof(DateRange));
    }

    /// <summary>Replaces the days the membership is in effect.</summary>
    public void Update(MembershipDateRange dateRange)
    {
        DateRange = dateRange;
    }

    /// <summary>Whether the membership had ended before <paramref name="date"/>.</summary>
    public bool IsPastOn(LocalDate date)
    {
        return DateRange.End.HasValue && DateRange.End < date;
    }

    /// <summary>Whether the membership is in effect on <paramref name="date"/>.</summary>
    public bool IsActiveOn(LocalDate date)
    {
        return DateRange.Includes(date);
    }

    /// <summary>Whether the membership starts after <paramref name="date"/>.</summary>
    public bool IsFutureOn(LocalDate date)
    {
        return date < DateRange.Start;
    }

    /// <summary>Whether the membership is past, active or future on <paramref name="date"/>.</summary>
    public MembershipState StateOn(LocalDate date)
    {
        if (IsPastOn(date)) { return MembershipState.Past; }
        if (IsActiveOn(date)) { return MembershipState.Active; }
        return MembershipState.Future;
    }
}
