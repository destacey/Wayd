using Ardalis.GuardClauses;
using CSharpFunctionalExtensions;
using NodaTime;
using Wayd.Common.Domain.Data;
using Wayd.Common.Domain.Events.BusinessOrganizations;
using Wayd.Common.Extensions;
using Wayd.Common.Models;

namespace Wayd.Common.Domain.BusinessOrganizations;

/// <summary>
/// A part of the business that is accountable for work: a node in the one company-wide tree, above any module's own
/// hierarchy. It describes accountability and restricts nothing.
/// </summary>
/// <remarks>
/// Its place in the tree is a run of <see cref="ParentPeriods"/> with no gaps, from the day it joins until it ends. The
/// root has none and is always there. Changing a parent takes the whole <see cref="BusinessOrganizationTree"/>, because
/// whether a change is allowed depends on what is above and beneath.
/// </remarks>
public sealed class BusinessOrganization : BaseAuditableEntity, IHasIdAndKey
{
    /// <summary>The longest name an organization has.</summary>
    public const int NameMaxLength = 128;

    /// <summary>The longest description an organization has.</summary>
    public const int DescriptionMaxLength = 1024;

    private readonly List<BusinessOrganizationParentPeriod> _parentPeriods = [];

    private BusinessOrganization() { }

    private BusinessOrganization(string name, BusinessOrganizationCode code, string? description, Guid? levelLabelId, bool isRoot)
    {
        Name = name;
        Code = code;
        Description = description;
        LevelLabelId = levelLabelId;
        IsRoot = isRoot;
    }

    /// <summary>The organization's database-generated number, used in its URL.</summary>
    public int Key { get; private init; }

    /// <summary>What the organization is called. Two may share a name.</summary>
    public string Name
    {
        get;
        private set => field = Guard.Against.NullOrWhiteSpace(value, nameof(Name)).Trim();
    } = null!;

    /// <summary>Its short code, unique among business organizations.</summary>
    public BusinessOrganizationCode Code
    {
        get;
        private set => field = Guard.Against.Null(value, nameof(Code));
    } = null!;

    /// <summary>What the organization is for.</summary>
    public string? Description
    {
        get;
        private set => field = value.NullIfWhiteSpacePlusTrim();
    }

    /// <summary>The name for its level, such as Division. It describes the organization and nothing depends on it.</summary>
    public Guid? LevelLabelId { get; private set; }

    /// <summary>Whether it is the top of the tree, which has no parent and cannot be ended or deleted.</summary>
    public bool IsRoot { get; private init; }

    /// <summary>When it has been, is and will be beneath each parent, in date order. Empty only for the root.</summary>
    public IReadOnlyList<BusinessOrganizationParentPeriod> ParentPeriods => [.. _parentPeriods.OrderBy(p => p.DateRange.Start)];

    /// <summary>The first day it is in the tree; null for the root, which always is.</summary>
    public LocalDate? StartsOn => _parentPeriods.Count == 0 ? null : _parentPeriods.Min(p => p.DateRange.Start);

    /// <summary>The last day it is in the tree; null when it has no end.</summary>
    public LocalDate? EndsOn => _parentPeriods.MaxBy(p => p.DateRange.Start)?.DateRange.End;

    /// <summary>The period covering the day, or null for the root and on a day it is not in the tree.</summary>
    public BusinessOrganizationParentPeriod? ParentPeriodOn(LocalDate date) => _parentPeriods.FirstOrDefault(p => p.Includes(date));

    /// <summary>Whether it is planned, active or ended on the day.</summary>
    public BusinessOrganizationState StateOn(LocalDate date) =>
        date < StartsOn ? BusinessOrganizationState.Planned
        : date > EndsOn ? BusinessOrganizationState.Ended
        : BusinessOrganizationState.Active;

    /// <summary>Creates the top of the tree. The caller makes sure there is only one.</summary>
    public static Result<BusinessOrganization> CreateRoot(string name, BusinessOrganizationCode code, string? description, EventActor actor, Instant timestamp)
    {
        var error = ValidateDetails(name, description);
        if (error is not null)
            return Result.Failure<BusinessOrganization>(error);

        var root = new BusinessOrganization(name, code, description, levelLabelId: null, isRoot: true);
        root.RaiseCreated(parentId: null, startsOn: null, actor, timestamp);

        return root;
    }

    /// <summary>
    /// Creates an organization beneath a parent from a day, past or future, and adds it to the tree. Whether another has
    /// the code, and whether the label can be given, are the caller's to check.
    /// </summary>
    /// <param name="tree">Every organization, with its parent periods.</param>
    /// <param name="startsOn">The first day it is in the tree.</param>
    /// <param name="endsOn">The last day it is in the tree, for one recorded after it ended; null when it has no end.</param>
    public static Result<BusinessOrganization> Create(
        BusinessOrganizationTree tree, string name, BusinessOrganizationCode code, string? description, Guid? levelLabelId,
        Guid parentId, LocalDate startsOn, LocalDate? endsOn, EventActor actor, Instant timestamp)
    {
        Guard.Against.Null(tree);

        var error = ValidateDetails(name, description);
        if (error is not null)
            return Result.Failure<BusinessOrganization>(error);
        if (endsOn < startsOn)
            return Result.Failure<BusinessOrganization>("The end date cannot be before the start date.");

        var inTree = new FlexibleDateRange(startsOn, endsOn);
        var organization = new BusinessOrganization(name, code, description, levelLabelId, isRoot: false);
        var allowed = tree.Check(organization, [new(parentId, inTree)]);
        if (allowed.IsFailure)
            return Result.Failure<BusinessOrganization>(allowed.Error);

        organization._parentPeriods.Add(new BusinessOrganizationParentPeriod(organization.Id, parentId, inTree));
        tree.Add(organization);
        organization.RaiseCreated(parentId, startsOn, actor, timestamp);
        if (endsOn is { } last)
            organization.RaiseEnded(parentId, last, actor, timestamp);

        return organization;
    }

    /// <summary>
    /// Changes the name, code, description and level label. Whether another has the code, and whether the label can be
    /// given, are the caller's to check. Raises nothing when nothing changed.
    /// </summary>
    public Result UpdateDetails(string name, BusinessOrganizationCode code, string? description, Guid? levelLabelId, EventActor actor, Instant timestamp)
    {
        var error = ValidateDetails(name, description);
        if (error is not null)
            return Result.Failure(error);

        var previous = Details();

        Name = name;
        Code = code;
        Description = description;
        LevelLabelId = levelLabelId;

        var current = Details();
        if (current != previous)
            Raise(() => new BusinessOrganizationDetailsUpdatedEvent(Id, Key, current.Name, current.Code, current.Description, current.LevelLabelId, previous, actor, timestamp));

        return Result.Success();
    }

    /// <summary>
    /// Moves it beneath another parent from a day, past or future: the period covering that day closes the day before and
    /// a new one takes the rest of it.
    /// </summary>
    /// <param name="tree">Every organization, with its parent periods.</param>
    /// <param name="parentId">The new parent.</param>
    /// <param name="effectiveOn">The first day beneath the new parent.</param>
    public Result Move(BusinessOrganizationTree tree, Guid parentId, LocalDate effectiveOn, EventActor actor, Instant timestamp)
    {
        Guard.Against.Null(tree);

        if (IsRoot)
            return Result.Failure(RootHasNoParent);

        var periods = ParentPeriods;
        var index = periods.ToList().FindIndex(p => p.Includes(effectiveOn));
        if (index < 0)
            return Result.Failure($"{Name} is not in the tree on {effectiveOn.ToIso()}.");

        var closing = periods[index];
        if (closing.ParentId == parentId)
            return Result.Failure($"{Name} is already beneath that parent on {effectiveOn.ToIso()}.");
        if (closing.DateRange.Start == effectiveOn)
            return Result.Failure($"A parent period already starts on {effectiveOn.ToIso()}. Correct it instead.");
        if (index + 1 < periods.Count && periods[index + 1].ParentId == parentId)
            return Result.Failure($"{Name} already moves to that parent on {periods[index + 1].DateRange.Start.ToIso()}. Correct that period's start instead.");

        var proposed = Propose(periods);
        proposed[index] = proposed[index] with { DateRange = new(closing.DateRange.Start, effectiveOn.PlusDays(-1)) };
        proposed.Insert(index + 1, new(parentId, new(effectiveOn, closing.DateRange.End)));

        var allowed = tree.Check(this, proposed);
        if (allowed.IsFailure)
            return allowed;

        var before = PeriodValues();
        var fromParentId = closing.ParentId;
        var opened = new BusinessOrganizationParentPeriod(Id, parentId, new(effectiveOn, closing.DateRange.End));
        closing.Rewrite(fromParentId, new(closing.DateRange.Start, effectiveOn.PlusDays(-1)));
        _parentPeriods.Add(opened);

        var after = PeriodValues();
        Raise(() => new BusinessOrganizationMovedEvent(Id, Key, fromParentId, parentId, effectiveOn, after, before, actor, timestamp));

        return Result.Success();
    }

    /// <summary>
    /// Rewrites a period that was recorded wrongly: its parent, the day it starts, or both. The period before it is
    /// lengthened or shortened to meet it, and given a neighbour's parent it becomes part of that neighbour. Raises nothing
    /// when nothing changed.
    /// </summary>
    /// <param name="tree">Every organization, with its parent periods.</param>
    /// <param name="periodId">The period to rewrite.</param>
    /// <param name="parentId">The parent it should have had.</param>
    /// <param name="start">The day it should have started.</param>
    public Result CorrectParentPeriod(BusinessOrganizationTree tree, Guid periodId, Guid parentId, LocalDate start, EventActor actor, Instant timestamp)
    {
        Guard.Against.Null(tree);

        if (IsRoot)
            return Result.Failure(RootHasNoParent);

        var periods = ParentPeriods;
        var index = periods.ToList().FindIndex(p => p.Id == periodId);
        if (index < 0)
            return Result.Failure(PeriodNotFound);

        var period = periods[index];
        var (fromParentId, fromStart) = (period.ParentId, period.DateRange.Start);
        if (fromParentId == parentId && fromStart == start)
            return Result.Success();

        if (period.DateRange.End is { } end && start > end)
            return Result.Failure($"The period ends on {end.ToIso()}, so it cannot start after that.");
        if (index > 0 && start <= periods[index - 1].DateRange.Start)
            return Result.Failure($"The period before starts on {periods[index - 1].DateRange.Start.ToIso()}, so this one must start after that.");
        var corrected = periods.Select(p => (Period: p, Proposed: new ProposedParentPeriod(p.ParentId, p.DateRange))).ToList();
        corrected[index] = (period, new(parentId, new(start, period.DateRange.End)));
        if (index > 0)
            corrected[index - 1] = (periods[index - 1], new(periods[index - 1].ParentId, new(periods[index - 1].DateRange.Start, start.PlusDays(-1))));

        var before = PeriodValues();
        var rewritten = RewritePeriods(tree, corrected);
        if (rewritten.IsFailure)
            return rewritten;

        var after = PeriodValues();
        Raise(() => new BusinessOrganizationParentPeriodCorrectedEvent(Id, Key, periodId, fromParentId, parentId, fromStart, start, after, before, actor, timestamp));

        return Result.Success();
    }

    /// <summary>
    /// Takes back a move, planned or past: the period it opened is removed and the one before runs on in its place,
    /// through the next one too when that goes back to the same parent.
    /// </summary>
    /// <param name="tree">Every organization, with its parent periods.</param>
    /// <param name="periodId">The period the move opened.</param>
    public Result CancelMove(BusinessOrganizationTree tree, Guid periodId, EventActor actor, Instant timestamp)
    {
        Guard.Against.Null(tree);

        if (IsRoot)
            return Result.Failure(RootHasNoParent);

        var periods = ParentPeriods;
        var index = periods.ToList().FindIndex(p => p.Id == periodId);
        if (index < 0)
            return Result.Failure(PeriodNotFound);
        if (index == 0)
            return Result.Failure("This is the organization's first parent, not a move. Correct it instead.");

        var (previous, canceled) = (periods[index - 1], periods[index]);
        var (fromParentId, toParentId, effectiveOn) = (canceled.ParentId, previous.ParentId, canceled.DateRange.Start);

        var remaining = periods.Select(p => (Period: p, Proposed: new ProposedParentPeriod(p.ParentId, p.DateRange))).ToList();
        remaining[index - 1] = (previous, new(previous.ParentId, new(previous.DateRange.Start, canceled.DateRange.End)));
        remaining.RemoveAt(index);

        var before = PeriodValues();
        var rewritten = RewritePeriods(tree, remaining);
        if (rewritten.IsFailure)
            return rewritten;

        var after = PeriodValues();
        Raise(() => new BusinessOrganizationMoveCanceledEvent(Id, Key, fromParentId, toParentId, effectiveOn, after, before, actor, timestamp));

        return Result.Success();
    }

    /// <summary>
    /// Ends it after a day, past or future. It keeps its history. Fails while another organization is beneath it after
    /// that day, a move is planned for later, or it owns a record after that day and no successor is named.
    /// </summary>
    /// <param name="tree">Every organization and ownership, with their periods.</param>
    /// <param name="lastDay">The last day it is in the tree.</param>
    /// <param name="successorId">The organization that owns, from the next day, every record this one would have.</param>
    public Result End(BusinessOrganizationTree tree, LocalDate lastDay, Guid? successorId, EventActor actor, Instant timestamp)
    {
        Guard.Against.Null(tree);

        if (IsRoot)
            return Result.Failure("The top of the tree cannot be ended.");

        var periods = ParentPeriods;
        var last = periods[^1];
        if (last.DateRange.End is { } end)
            return Result.Failure($"{Name} already ends on {end.ToIso()}. Correct its last day instead.");

        var ended = SetLastDay(tree, lastDay, successorId, actor, timestamp);
        if (ended.IsSuccess)
            RaiseEnded(last.ParentId, lastDay, actor, timestamp);

        return ended;
    }

    /// <summary>
    /// Rewrites a last day that was recorded wrongly, past or future. Fails as <see cref="End"/> does. A later day does
    /// not bring back the records it handed over. Raises nothing when nothing changed.
    /// </summary>
    /// <param name="tree">Every organization and ownership, with their periods.</param>
    /// <param name="lastDay">The day that should have been its last.</param>
    /// <param name="successorId">As for <see cref="End"/>, when the day is earlier.</param>
    public Result CorrectEnd(BusinessOrganizationTree tree, LocalDate lastDay, Guid? successorId, EventActor actor, Instant timestamp)
    {
        Guard.Against.Null(tree);

        if (IsRoot || EndsOn is not { } previousLastDay)
            return Result.Failure($"{Name} has no end to correct.");
        if (previousLastDay == lastDay)
            return Result.Success();

        var corrected = SetLastDay(tree, lastDay, successorId, actor, timestamp);
        if (corrected.IsFailure)
            return corrected;

        var parentId = ParentPeriods[^1].ParentId;
        Raise(() => new BusinessOrganizationEndCorrectedEvent(Id, Key, parentId, previousLastDay, lastDay, actor, timestamp));

        return Result.Success();
    }

    /// <summary>
    /// Takes back its end, as though it had never ended: it stays beneath its last parent. The records it handed over stay
    /// with the organization that took them.
    /// </summary>
    /// <param name="tree">Every organization, with its parent periods.</param>
    public Result Reinstate(BusinessOrganizationTree tree, EventActor actor, Instant timestamp)
    {
        Guard.Against.Null(tree);

        var periods = ParentPeriods;
        if (IsRoot || periods[^1].DateRange.End is not { } previousEnd)
            return Result.Failure($"{Name} has no end to take back.");

        var proposed = Propose(periods);
        proposed[^1] = proposed[^1] with { DateRange = new(periods[^1].DateRange.Start) };
        var allowed = tree.Check(this, proposed);
        if (allowed.IsFailure)
            return allowed;

        var last = periods[^1];
        last.Rewrite(last.ParentId, new(last.DateRange.Start));
        var parentId = last.ParentId;
        Raise(() => new BusinessOrganizationReinstatedEvent(Id, Key, parentId, previousEnd, actor, timestamp));

        return Result.Success();
    }

    /// <summary>
    /// Records that it is being deleted, which only one nothing has ever referred to can be. The caller then removes it.
    /// </summary>
    /// <param name="tree">Every organization, with its parent periods.</param>
    public Result Delete(BusinessOrganizationTree tree, EventActor actor, Instant timestamp)
    {
        Guard.Against.Null(tree);

        if (IsRoot)
            return Result.Failure("The top of the tree cannot be deleted.");
        if (tree.IsParentOfAny(Id))
            return Result.Failure($"Other organizations are, were or will be beneath {Name}, so it cannot be deleted. End it instead.");
        if (tree.IsOwnerOfAny(Id))
            return Result.Failure($"{Name} owns, owned or will own records, so it cannot be deleted. End it instead.");

        AddDomainEvent(new BusinessOrganizationDeletedEvent(Id, Key, Name, Code, ParentPeriods[^1].ParentId, actor, timestamp));

        return Result.Success();
    }

    private const string RootHasNoParent = "The top of the tree has no parent.";

    /// <summary>The failure when a parent period to correct or cancel is not one of the organization's.</summary>
    public const string PeriodNotFound = "The parent period was not found.";

    private Result SetLastDay(BusinessOrganizationTree tree, LocalDate lastDay, Guid? successorId, EventActor actor, Instant timestamp)
    {
        if (successorId == Id)
            return Result.Failure($"{Name} cannot take over from itself.");
        if (successorId is { } id && tree.Find(id) is null)
            return Result.Failure("The business organization to take over was not found.");

        var periods = ParentPeriods;
        var last = periods[^1];
        if (lastDay < last.DateRange.Start)
        {
            return Result.Failure(periods.Count == 1
                ? $"{Name} starts on {last.DateRange.Start.ToIso()}, so it cannot end before that."
                : $"{Name} moves on {last.DateRange.Start.ToIso()}. Cancel that move to end it before then.");
        }

        var proposed = Propose(periods);
        proposed[^1] = proposed[^1] with { DateRange = new(last.DateRange.Start, lastDay) };

        var allowed = tree.Check(this, proposed, handingOver: successorId is not null);
        if (allowed.IsFailure)
            return allowed;

        if (successorId is { } successor)
        {
            // Every record is checked before any is changed, so a refusal leaves all of them as they were.
            var owned = tree.OwnedAfter(Id, lastDay);
            foreach (var ownership in owned)
            {
                var takenOver = ownership.CheckHandOver(tree, Id, successor, lastDay);
                if (takenOver.IsFailure)
                    return takenOver;
            }

            foreach (var ownership in owned)
                ownership.HandOver(Id, successor, lastDay, actor, timestamp);
        }

        last.Rewrite(last.ParentId, new(last.DateRange.Start, lastDay));

        return Result.Success();
    }

    /// <summary>
    /// Makes these its parent periods, joining neighbours that have the same parent. Changes nothing when the tree
    /// refuses them.
    /// </summary>
    /// <param name="tree">Every organization, with its parent periods.</param>
    /// <param name="periods">The periods that stay, each with its new values, in date order and without gaps.</param>
    private Result RewritePeriods(BusinessOrganizationTree tree, List<(BusinessOrganizationParentPeriod Period, ProposedParentPeriod Proposed)> periods)
    {
        for (var i = periods.Count - 1; i > 0; i--)
        {
            var (earlier, later) = (periods[i - 1], periods[i]);
            if (earlier.Proposed.ParentId != later.Proposed.ParentId)
                continue;

            periods[i - 1] = (earlier.Period, new(earlier.Proposed.ParentId, new(earlier.Proposed.DateRange.Start, later.Proposed.DateRange.End)));
            periods.RemoveAt(i);
        }

        return tree.Check(this, [.. periods.Select(p => p.Proposed)])
            .Tap(() =>
            {
                _parentPeriods.RemoveAll(p => !periods.Exists(kept => kept.Period.Id == p.Id));
                foreach (var (period, proposed) in periods)
                    period.Rewrite(proposed.ParentId, proposed.DateRange);
            });
    }

    private BusinessOrganizationDetailsValues Details() => new(Name, Code, Description, LevelLabelId);

    private BusinessOrganizationParentPeriodValues[] PeriodValues() =>
        [.. ParentPeriods.Select(p => new BusinessOrganizationParentPeriodValues(p.Id, p.ParentId, p.DateRange))];

    private static List<ProposedParentPeriod> Propose(IEnumerable<BusinessOrganizationParentPeriod> periods) =>
        [.. periods.Select(p => new ProposedParentPeriod(p.ParentId, p.DateRange))];

    private void RaiseCreated(Guid? parentId, LocalDate? startsOn, EventActor actor, Instant timestamp)
    {
        // Captured now, not when the action runs: the import may change the record before its first save.
        var created = Details();
        Raise(() => new BusinessOrganizationCreatedEvent(Id, Key, created.Name, created.Code, created.Description, created.LevelLabelId, parentId, startsOn, actor, timestamp));
    }

    private void RaiseEnded(Guid parentId, LocalDate lastDay, EventActor actor, Instant timestamp) =>
        Raise(() => new BusinessOrganizationEndedEvent(Id, Key, parentId, lastDay, actor, timestamp));

    // The payload carries the key, which is zero until the first save assigns it.
    private void Raise(Func<DomainEvent> build)
    {
        if (Key == 0)
            AddPostPersistenceAction(() => AddDomainEvent(build()));
        else
            AddDomainEvent(build());
    }

    private static string? ValidateDetails(string name, string? description)
    {
        if (string.IsNullOrWhiteSpace(name))
            return "An organization needs a name.";
        if (name.Trim().Length > NameMaxLength)
            return $"An organization's name can be at most {NameMaxLength} characters.";
        if (description?.Trim().Length > DescriptionMaxLength)
            return $"An organization's description can be at most {DescriptionMaxLength} characters.";

        return null;
    }
}
