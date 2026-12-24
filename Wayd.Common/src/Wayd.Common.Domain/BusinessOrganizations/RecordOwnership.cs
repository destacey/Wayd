using Ardalis.GuardClauses;
using CSharpFunctionalExtensions;
using NodaTime;
using Wayd.Common.Domain.Data;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Events.BusinessOrganizations;
using Wayd.Common.Models;

namespace Wayd.Common.Domain.BusinessOrganizations;

/// <summary>
/// Which business organization is set as accountable for one record, such as a portfolio, over time.
/// </summary>
/// <remarks>
/// <para>
/// Its <see cref="Periods"/> run without gaps from the first day an owner was set, and the last has no end. Before that
/// day, and for a record with no ownership at all, the owner is the root of the tree.
/// </para>
/// <para>
/// <strong>What is set here counts only on the days the record has no parent of its own.</strong> On every other day it
/// inherits its parent's owner. The record's module knows its parents, so <c>GetRecordOwnersQuery</c> answers who owns a
/// record; never read it from here.
/// </para>
/// <para>
/// The id is derived from the subject, so a record has exactly one possible ownership. Change one while holding the
/// tree's lock: whether an organization can own a record on a day depends on when it is in the tree.
/// </para>
/// </remarks>
public sealed class RecordOwnership : BaseEntity<Guid>
{
    // Changing this gives every row a new id, orphaning it and its activity history.
    private static readonly Guid _idNamespace = new("b7a1c0de-5d3f-4c62-9a08-6f2e41d7935b");

    /// <summary>The failure when a period to correct is not one of the record's.</summary>
    public const string PeriodNotFound = "The owner period was not found.";

    private readonly List<RecordOwnerPeriod> _periods = [];

    private RecordOwnership() { }

    private RecordOwnership(OwnershipSubjectTypeDescriptor subjectType, Guid subjectId)
    {
        Id = IdFor(subjectType, subjectId);
        SubjectType = subjectType.Key;
        SubjectAggregateType = subjectType.ActivityAggregateType;
        SubjectId = subjectId;
    }

    /// <summary>The registered subject type of the record, such as <c>organization.team</c>.</summary>
    public string SubjectType { get; private init; } = null!;

    /// <summary>
    /// The aggregate type the record's own activity is filed under. Stored, so a handover can file its events when the
    /// record's module is no longer registered.
    /// </summary>
    public string SubjectAggregateType { get; private init; } = null!;

    /// <summary>The record's id.</summary>
    public Guid SubjectId { get; private init; }

    /// <summary>The owners set for the record, in date order, without gaps and with no end on the last.</summary>
    public IReadOnlyList<RecordOwnerPeriod> Periods => [.. _periods.OrderBy(p => p.DateRange.Start)];

    /// <summary>The id of a record's ownership, whether or not it exists.</summary>
    public static Guid IdFor(OwnershipSubjectTypeDescriptor subjectType, Guid subjectId) =>
        NameBasedUuid.Create(_idNamespace, $"{Guard.Against.Null(subjectType).Key}:{subjectId}");

    /// <summary>
    /// Sets the first owner of a record from a day, past or future, and adds the ownership to the tree. Whether the
    /// record can have an owner set that day is the caller's to check.
    /// </summary>
    /// <param name="tree">Every organization and ownership.</param>
    /// <param name="organizationId">The owner.</param>
    /// <param name="effectiveOn">The first day it is the owner.</param>
    /// <param name="lastDay">The last day it is the owner, after which the root is again; null when it stays the owner.</param>
    public static Result<RecordOwnership> Create(
        BusinessOrganizationTree tree, OwnershipSubjectTypeDescriptor subjectType, Guid subjectId,
        Guid organizationId, LocalDate effectiveOn, LocalDate? lastDay, EventActor actor, Instant timestamp)
    {
        Guard.Against.Null(tree);
        Guard.Against.Null(subjectType);
        Guard.Against.Default(subjectId);

        var ownership = new RecordOwnership(subjectType, subjectId);
        var changed = ownership.ChangeOwner(tree, organizationId, effectiveOn, lastDay, actor, timestamp);
        if (changed.IsFailure)
            return Result.Failure<RecordOwnership>(changed.Error);

        tree.Add(ownership);

        return ownership;
    }

    /// <summary>
    /// Gives the record another owner from a day, past or future: the period covering that day closes the day before and
    /// a new one takes the rest of it. A day before the first period puts a new one ahead of it.
    /// </summary>
    /// <param name="tree">Every organization and ownership.</param>
    /// <param name="organizationId">The new owner.</param>
    /// <param name="effectiveOn">The first day it is the owner.</param>
    /// <param name="lastDay">
    /// The last day it is the owner, after which the owner it replaced is again. Null when it stays the owner until the
    /// next change, which an organization that ends before then is refused.
    /// </param>
    public Result ChangeOwner(BusinessOrganizationTree tree, Guid organizationId, LocalDate effectiveOn, LocalDate? lastDay, EventActor actor, Instant timestamp)
    {
        Guard.Against.Null(tree);

        if (lastDay < effectiveOn)
            return Result.Failure("The last day cannot be before the first.");

        var entries = Entries();
        var covering = entries.FindLastIndex(e => e.Start <= effectiveOn);
        if (covering >= 0 && entries[covering].Start == effectiveOn)
        {
            return Result.Failure(entries[covering].OrganizationId == organizationId
                ? $"That business organization is already the owner on {effectiveOn.ToIso()}."
                : $"An owner period already starts on {effectiveOn.ToIso()}. Correct it instead.");
        }

        var fromOrganizationId = covering >= 0 ? entries[covering].OrganizationId : tree.Root.Id;
        if (fromOrganizationId == organizationId)
            return Result.Failure($"That business organization is already the owner on {effectiveOn.ToIso()}.");

        LocalDate? nextStart = covering + 1 < entries.Count ? entries[covering + 1].Start : null;
        if (lastDay >= nextStart)
            return Result.Failure($"The owner changes on {nextStart.Value.ToIso()}, so the last day must be before that.");

        LocalDate? returnsOn = lastDay is { } last && last.PlusDays(1) != nextStart ? last.PlusDays(1) : null;
        if (returnsOn is null && nextStart is { } next && entries[covering + 1].OrganizationId == organizationId)
            return Result.Failure($"That business organization already becomes the owner on {next.ToIso()}. Correct that period's start instead.");

        entries.Insert(covering + 1, new(null, organizationId, effectiveOn));
        if (returnsOn is { } day)
            entries.Insert(covering + 2, new(null, fromOrganizationId, day));
        MergeNeighbours(entries);

        var allowed = Check(tree, entries);
        if (allowed.IsFailure)
            return allowed;

        var before = PeriodValues();
        Apply(entries);
        AddDomainEvent(new RecordOwnerChangedEvent(
            Id, SubjectType, SubjectAggregateType, SubjectId, fromOrganizationId, organizationId, effectiveOn, PeriodValues(), before, actor, timestamp));

        return Result.Success();
    }

    /// <summary>
    /// Rewrites a period that was recorded wrongly: its owner, the day it starts, or both. The period before it is
    /// lengthened or shortened to meet it, and given a neighbour's owner it becomes part of that neighbour, which is how
    /// a change that will not happen is taken back. Raises nothing when nothing changed.
    /// </summary>
    /// <param name="tree">Every organization and ownership.</param>
    /// <param name="periodId">The period to rewrite.</param>
    /// <param name="organizationId">The owner it should have had.</param>
    /// <param name="start">The day it should have started; ignored when it becomes part of the period before.</param>
    public Result CorrectPeriod(BusinessOrganizationTree tree, Guid periodId, Guid organizationId, LocalDate start, EventActor actor, Instant timestamp)
    {
        Guard.Against.Null(tree);

        var entries = Entries();
        var index = entries.FindIndex(e => e.Period!.Id == periodId);
        if (index < 0)
            return Result.Failure(PeriodNotFound);

        var (fromOrganizationId, fromStart) = (entries[index].OrganizationId, entries[index].Start);
        if (fromOrganizationId == organizationId && fromStart == start)
            return Result.Success();

        // Joining the period before leaves no start of its own, so the event must not record one.
        if (JoinsPeriodBefore(periodId, organizationId))
            start = fromStart;

        if (index + 1 < entries.Count && start >= entries[index + 1].Start)
            return Result.Failure($"The period ends on {entries[index + 1].Start.PlusDays(-1).ToIso()}, so it cannot start after that.");
        if (index > 0 && start <= entries[index - 1].Start)
            return Result.Failure($"The period before starts on {entries[index - 1].Start.ToIso()}, so this one must start after that.");

        entries[index] = entries[index] with { OrganizationId = organizationId, Start = start };
        MergeNeighbours(entries);

        var allowed = Check(tree, entries);
        if (allowed.IsFailure)
            return allowed;

        var before = PeriodValues();
        Apply(entries);
        AddDomainEvent(new RecordOwnerPeriodCorrectedEvent(
            Id, SubjectType, SubjectAggregateType, SubjectId, periodId, fromOrganizationId, organizationId, fromStart, start, PeriodValues(), before, actor, timestamp));

        return Result.Success();
    }

    /// <summary>
    /// Whether the period, given this owner, becomes part of the one before it, and so has no start of its own to check.
    /// </summary>
    public bool JoinsPeriodBefore(Guid periodId, Guid organizationId) =>
        _periods.Find(p => p.Id == periodId) is { } period
        && _periods.Exists(p => p.OrganizationId == organizationId && p.DateRange.End == period.DateRange.Start.PlusDays(-1));

    /// <summary>
    /// Records that the ownership goes because its record is being deleted. The caller then removes it; the database
    /// removes its periods.
    /// </summary>
    public void Remove(EventActor actor, Instant timestamp) =>
        AddDomainEvent(new RecordOwnershipRemovedEvent(Id, SubjectType, SubjectAggregateType, SubjectId, PeriodValues(), actor, timestamp));

    /// <summary>Whether <paramref name="organizationId"/> is set as the owner on any day after <paramref name="date"/>.</summary>
    internal bool IsOwnedAfter(Guid organizationId, LocalDate date) =>
        _periods.Exists(p => p.OrganizationId == organizationId && p.DateRange.EffectiveEnd > date);

    /// <summary>Whether <see cref="HandOver"/> would be allowed. Changes nothing.</summary>
    internal Result CheckHandOver(BusinessOrganizationTree tree, Guid fromOrganizationId, Guid toOrganizationId, LocalDate lastDay) =>
        Check(tree, HandedOver(fromOrganizationId, toOrganizationId, lastDay));

    /// <summary>
    /// Gives another organization every day after <paramref name="lastDay"/> that <paramref name="fromOrganizationId"/>
    /// is set as owner. Check it with <see cref="CheckHandOver"/> first.
    /// </summary>
    internal void HandOver(Guid fromOrganizationId, Guid toOrganizationId, LocalDate lastDay, EventActor actor, Instant timestamp)
    {
        if (!IsOwnedAfter(fromOrganizationId, lastDay))
            return;

        var firstStart = Periods.First(p => p.OrganizationId == fromOrganizationId && p.DateRange.EffectiveEnd > lastDay).DateRange.Start;
        var effectiveOn = LocalDate.Max(firstStart, lastDay.PlusDays(1));
        var entries = HandedOver(fromOrganizationId, toOrganizationId, lastDay);

        var before = PeriodValues();
        Apply(entries);
        AddDomainEvent(new RecordOwnerChangedEvent(
            Id, SubjectType, SubjectAggregateType, SubjectId, fromOrganizationId, toOrganizationId, effectiveOn, PeriodValues(), before, actor, timestamp));
    }

    private List<Entry> HandedOver(Guid fromOrganizationId, Guid toOrganizationId, LocalDate lastDay)
    {
        List<Entry> entries = [];
        foreach (var period in Periods)
        {
            var entry = new Entry(period, period.OrganizationId, period.DateRange.Start);
            if (period.OrganizationId != fromOrganizationId || period.DateRange.EffectiveEnd <= lastDay)
            {
                entries.Add(entry);
            }
            else if (period.DateRange.Start > lastDay)
            {
                entries.Add(entry with { OrganizationId = toOrganizationId });
            }
            else
            {
                entries.Add(entry);
                entries.Add(new(null, toOrganizationId, lastDay.PlusDays(1)));
            }
        }

        MergeNeighbours(entries);

        return entries;
    }

    private List<Entry> Entries() => [.. Periods.Select(p => new Entry(p, p.OrganizationId, p.DateRange.Start))];

    private static void MergeNeighbours(List<Entry> entries)
    {
        for (var i = entries.Count - 1; i > 0; i--)
        {
            if (entries[i - 1].OrganizationId == entries[i].OrganizationId)
                entries.RemoveAt(i);
        }
    }

    // Each runs to the day before the next, which is what leaves no gap and no overlap.
    private static FlexibleDateRange RangeOf(List<Entry> entries, int index) =>
        new(entries[index].Start, index + 1 < entries.Count ? entries[index + 1].Start.PlusDays(-1) : null);

    private static Result Check(BusinessOrganizationTree tree, List<Entry> entries)
    {
        for (var i = 0; i < entries.Count; i++)
        {
            var allowed = tree.CheckCanOwn(entries[i].OrganizationId, RangeOf(entries, i));
            if (allowed.IsFailure)
                return allowed;
        }

        return Result.Success();
    }

    private void Apply(List<Entry> entries)
    {
        _periods.RemoveAll(p => !entries.Exists(e => e.Period?.Id == p.Id));
        for (var i = 0; i < entries.Count; i++)
        {
            var (period, organizationId, _) = entries[i];
            if (period is null)
                _periods.Add(new RecordOwnerPeriod(Id, organizationId, RangeOf(entries, i)));
            else
                period.Rewrite(organizationId, RangeOf(entries, i));
        }
    }

    private RecordOwnerPeriodValues[] PeriodValues() =>
        [.. Periods.Select(p => new RecordOwnerPeriodValues(p.Id, p.OrganizationId, p.DateRange))];

    /// <summary>A period as a change would leave it; it has no <see cref="Period"/> yet when the change adds it.</summary>
    private readonly record struct Entry(RecordOwnerPeriod? Period, Guid OrganizationId, LocalDate Start);
}
