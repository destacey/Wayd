using Ardalis.GuardClauses;
using CSharpFunctionalExtensions;
using Wayd.Common.Domain.Enums;
using Wayd.Common.Domain.Enums.Planning;
using Wayd.Common.Domain.Events.Planning.Iterations;
using Wayd.Common.Domain.Interfaces;
using Wayd.Common.Domain.Interfaces.Planning.Iterations;
using Wayd.Common.Domain.Models;
using Wayd.Common.Domain.Models.Planning.Iterations;
using Wayd.Common.Domain.Events;
using Wayd.Work.Domain.Interfaces;
using NodaTime;

namespace Wayd.Work.Domain.Models;

/// <summary>
/// Represents an iteration, which is a time-boxed unit of work typically associated with a team.
/// </summary>
/// <remarks>An iteration is characterized by its name, type, date range, and ownership information.  Its state is not
/// stored: it follows the dates and is worked out when read (see <see cref="TeamSprintTimeline.StateAt"/>).</remarks>
public sealed class Iteration : BaseAuditableEntity, IHasIdAndKey, ISimpleIteration, IHasOptionalWorkTeam, IHasOwnershipInfo
{
    private readonly List<KeyValueObjectMetadata> _externalMetadata = [];
    private List<TeamDayOff> _teamDaysOff = [];

    private Iteration() { }

    private Iteration(string name, IterationType type, IterationDateRange dateRange, Guid? teamId, OwnershipInfo ownershipInfo, List<KeyValueObjectMetadata> externalMetadata)
    {
        Name = name;
        Type = type;
        DateRange = dateRange;
        TeamId = teamId;
        OwnershipInfo = Guard.Against.Null(ownershipInfo);

        if (OwnershipInfo.Ownership is Ownership.Managed)
        {
            _externalMetadata = externalMetadata ?? [];
        }
    }

    /// <summary>
    /// The unique key of the Iteration.  This is an alternate key to the Id.
    /// </summary>
    public int Key { get; private init; }

    /// <summary>
    /// The name of the Iteration.
    /// </summary>
    public string Name
    {
        get;
        private set => field = Guard.Against.NullOrWhiteSpace(value, nameof(Name)).Trim();
    } = default!;

    /// <summary>
    /// The type of iteration being performed.
    /// </summary>
    public IterationType Type { get; private set; }

    /// <summary>
    /// The date range of the iteration.
    /// </summary>
    public IterationDateRange DateRange { get; private set; } = default!;

    /// <summary>
    /// The team that owns this iteration, if applicable.
    /// </summary>
    public Guid? TeamId { get; private set; }

    /// <summary>
    /// The team that owns this iteration, if applicable.
    /// </summary>
    public WorkTeam? Team { get; private set; }

    /// <summary>
    /// The outside system the iteration corresponds to, joined when read; null when it has no external reference or
    /// Work holds no copy of its system. A sprint's link back to the system is built from it.
    /// </summary>
    public IterationSourceSystem? SourceSystem { get; private set; }

    /// <summary>
    /// When the team started the sprint, if it did. Recorded in Wayd and never synced, so the source
    /// system's updates leave it alone.
    /// </summary>
    public Instant? Started { get; private set; }

    /// <summary>
    /// When the team completed the sprint, if it did. Recorded in Wayd and never synced.
    /// </summary>
    public Instant? Completed { get; private set; }

    /// <summary>
    /// Days within the sprint the whole team is off for some or all of, beyond its working week and holiday
    /// calendar — an offsite, a hackathon. Recorded in Wayd and never synced. In date order.
    /// </summary>
    /// <remarks>
    /// Only the days within the current planned dates: each was within them when set, and one a later change
    /// to the dates from the source leaves outside is no longer listed. It is dropped on the next change.
    /// </remarks>
    public IReadOnlyList<TeamDayOff> TeamDaysOff => [.. _teamDaysOff.Where(d => DateRange.Includes(d.Date))];

    /// <summary>
    /// The sprint type the team set, which holds whatever the sprint's planning interval mapping says. Null
    /// when the sprint follows its mapping. Recorded in Wayd and never synced.
    /// </summary>
    public SprintType? SprintTypeOverride { get; private set; }

    /// <summary>
    /// The ownership information for this iteration.
    /// </summary>
    public OwnershipInfo OwnershipInfo { get; private set; } = default!;

    /// <summary>
    /// Gets a read-only collection of external metadata associated with the object.
    /// </summary>
    public IReadOnlyCollection<KeyValueObjectMetadata> ExternalMetadata => _externalMetadata.AsReadOnly();

    /// <summary>
    /// Applies the iteration as its source describes it. Each part that changed raises its own event: the
    /// details, the date range and the team change for different reasons.
    /// </summary>
    public Result Update(string name, IterationType type, IterationDateRange dateRange, Guid? teamId, EventActor actor, Instant timestamp)
    {
        var previousDetails = new IterationDetails(Name, Type);
        var previousDateRange = DateRange;
        var previousTeamId = TeamId;

        Name = name;
        Type = type;
        DateRange = dateRange;
        TeamId = teamId;

        // Compared after assignment because the Name setter trims.
        var details = new IterationDetails(Name, Type);
        if (details != previousDetails)
            AddKeyedDomainEvent(() => new IterationDetailsUpdatedEvent(Id, Key, details.Name, details.Type, previousDetails, actor, timestamp));

        var newDateRange = DateRange;
        if (newDateRange != previousDateRange)
            AddKeyedDomainEvent(() => new IterationDateRangeChangedEventV2(Id, Key, previousDateRange, newDateRange, actor, timestamp));

        var newTeamId = TeamId;
        if (newTeamId != previousTeamId)
            AddKeyedDomainEvent(() => new IterationTeamChangedEvent(Id, Key, previousTeamId, newTeamId, actor, timestamp));

        return Result.Success();
    }

    /// <summary>
    /// Records that the team started the sprint at <paramref name="startedAt"/>, now or earlier. A team has one
    /// open sprint at a time, so another that is still open must be completed first — at the same moment, for
    /// a team moving straight on.
    /// </summary>
    public Result Start(TeamSprintTimeline timeline, Instant startedAt, EventActor actor, Instant now)
    {
        if (timeline.OpenSprint is { } open && open != this)
            return Result.Failure($"{open.Name} is still open. Complete it to start this sprint.");

        var allowed = timeline.CanStart(this, startedAt, now);
        if (allowed.IsFailure)
            return allowed;

        Started = startedAt;
        AddDomainEvent(new SprintStartedEvent(Id, Key, startedAt, actor, now));

        return Result.Success();
    }

    /// <summary>
    /// Records that the team completed the sprint at <paramref name="completedAt"/>, now or earlier. A sprint
    /// the team did not start can still be completed once its default start has passed.
    /// </summary>
    public Result Complete(TeamSprintTimeline timeline, Instant completedAt, EventActor actor, Instant now)
    {
        var allowed = timeline.CanComplete(this, completedAt, now);
        if (allowed.IsFailure)
            return allowed;

        RecordCompleted(completedAt, actor, now);

        return Result.Success();
    }

    /// <summary>
    /// Clears the sprint's completion, while the team has not moved on to a later sprint.
    /// </summary>
    public Result Reopen(TeamSprintTimeline timeline, EventActor actor, Instant now)
    {
        var allowed = timeline.CanReopen(this);
        if (allowed.IsFailure)
            return allowed;

        var previousCompleted = Completed!.Value;
        Completed = null;
        AddDomainEvent(new SprintReopenedEvent(Id, Key, previousCompleted, actor, now));

        return Result.Success();
    }

    /// <summary>
    /// Sets the sprint's actual dates to its entry in <paramref name="correction"/>, which the team's timeline
    /// checked together with the other sprints it corrects. A null value reverts to the sprint's default. Raises
    /// nothing when the dates are unchanged.
    /// </summary>
    public void CorrectActualDates(TeamSprintCorrection correction, EventActor actor, Instant now)
    {
        if (!correction.Sprints.TryGetValue(this, out var current))
            throw new ArgumentException($"The correction does not include sprint {Id}.", nameof(correction));

        var previous = new SprintActualDates(Started, Completed);
        if (current == previous)
            return;

        Started = current.Started;
        Completed = current.Completed;
        AddDomainEvent(new SprintActualDatesCorrectedEvent(Id, Key, previous, current, actor, now));
    }

    /// <summary>
    /// Completes an open sprint now because the source system moved it to a team that already has an open
    /// sprint. Its actual dates are kept rather than cleared: they are the team's record, and a mistaken
    /// path change in the source must not erase it.
    /// </summary>
    public Result CompleteOnTeamMove(EventActor actor, Instant now)
    {
        if (Started is null || Completed is not null)
            return Result.Failure("Only an open sprint is completed when it moves to another team.");

        RecordCompleted(now, actor, now);

        return Result.Success();
    }

    /// <summary>
    /// Replaces the sprint's team days off with <paramref name="days"/>, ignoring exact repeats. Each must fall
    /// within the sprint's planned dates, be off for 1 to 100 percent of the day, and be listed once. Raises
    /// nothing when no day or percent changed.
    /// </summary>
    public Result SetTeamDaysOff(IEnumerable<TeamDayOff> days, EventActor actor, Instant now)
    {
        if (Type != IterationType.Sprint)
            return Result.Failure("Only a sprint has team days off.");

        var requested = days.Distinct().OrderBy(d => d.Date).ToList();
        if (requested.Any(d => !TeamDayOff.IsValidPercent(d.PercentOff)))
            return Result.Failure("A team day off must be off for 1 to 100 percent of the day.");

        if (requested.DistinctBy(d => d.Date).Count() != requested.Count)
            return Result.Failure("Each team day off can be listed only once.");

        if (DateRange.Start is null || DateRange.End is null || requested.Any(d => !DateRange.Includes(d.Date)))
            return Result.Failure("Team days off must fall within the sprint's planned dates.");

        var previous = _teamDaysOff;
        if (requested.SequenceEqual(previous))
            return Result.Success();

        List<LocalDate> requestedDates = [.. requested.Select(d => d.Date)];
        List<LocalDate> previousDates = [.. previous.Select(d => d.Date)];

        _teamDaysOff = requested;
        AddDomainEvent(new SprintTeamDaysOffChangedEvent(
            Id,
            Key,
            [.. requestedDates.Except(previousDates)],
            [.. previousDates.Except(requestedDates)],
            requestedDates,
            actor,
            now,
            [.. requested.Where(d => !d.IsFullDay)],
            [.. previous.Where(d => !d.IsFullDay)]));

        return Result.Success();
    }

    /// <summary>
    /// Sets the sprint's type, holding it whatever the sprint's planning interval mapping says. Raises nothing
    /// when the team had already set that type.
    /// </summary>
    public Result SetSprintType(SprintType sprintType, EventActor actor, Instant now)
    {
        if (Type != IterationType.Sprint)
            return Result.Failure("Only a sprint has a sprint type.");

        var previous = SprintTypeOverride;
        SprintTypeOverride = sprintType;
        if (SprintTypeOverride == previous)
            return Result.Success();

        AddDomainEvent(new SprintTypeSetEvent(Id, Key, previous, sprintType, actor, now));

        return Result.Success();
    }

    /// <summary>
    /// Clears the type the team set, so the sprint follows its planning interval mapping again. Raises nothing
    /// when the team had not set one.
    /// </summary>
    public Result ClearSprintType(EventActor actor, Instant now)
    {
        if (Type != IterationType.Sprint)
            return Result.Failure("Only a sprint has a sprint type.");

        if (SprintTypeOverride is not { } previous)
            return Result.Success();

        SprintTypeOverride = null;
        AddDomainEvent(new SprintTypeClearedEvent(Id, Key, previous, actor, now));

        return Result.Success();
    }

    /// <summary>
    /// Works out the sprint's type: the one the team set, otherwise the one <paramref name="mappedCategory"/>
    /// declares, otherwise standard.
    /// </summary>
    /// <param name="mappedCategory">The category of the planning interval iteration the sprint is mapped to, or
    /// null when it is not mapped.</param>
    public ResolvedSprintType ResolveSprintType(IterationCategory? mappedCategory) =>
        ResolvedSprintType.From(SprintTypeOverride, mappedCategory);

    private void RecordCompleted(Instant completed, EventActor actor, Instant timestamp)
    {
        Completed = completed;
        AddDomainEvent(new SprintCompletedEvent(Id, Key, completed, actor, timestamp));
    }

    /// <summary>
    /// Hands the managed iteration to Wayd's users, as part of releasing its workspace: a sync that still read its
    /// project would adopt it straight back. The external reference and metadata are kept, so a later sync of the
    /// same project adopts the iteration instead of creating a second one.
    /// </summary>
    /// <param name="actor">Who released the iteration, for the event.</param>
    /// <param name="timestamp">The timestamp of the change.</param>
    /// <returns>Success, or a failure when the iteration is not managed.</returns>
    public Result Release(EventActor actor, Instant timestamp)
    {
        var released = OwnershipInfo.Release();
        if (released.IsFailure)
            return Result.Failure(released.Error);

        OwnershipInfo = released.Value;

        var reference = OwnershipInfo;
        AddKeyedDomainEvent(() => new IterationReleasedEvent(Id, Key, reference.Connector!.Value, reference.SystemId, reference.ExternalId!, actor, timestamp));

        return Result.Success();
    }

    /// <summary>
    /// Hands an iteration Wayd owns to the sync of the given outside record, keeping its id and key. An iteration
    /// released from a sync can only be adopted as the record it was released from.
    /// </summary>
    /// <param name="reference">The outside record the iteration corresponds to.</param>
    /// <param name="actor">Who adopted the iteration, for the event.</param>
    /// <param name="timestamp">The timestamp of the change.</param>
    /// <returns>Success, or the reason the iteration cannot be adopted.</returns>
    public Result Adopt(ExternalReference reference, EventActor actor, Instant timestamp)
    {
        var previous = OwnershipInfo;
        var adopted = previous.Adopt(reference);
        if (adopted.IsFailure)
            return Result.Failure(adopted.Error);

        OwnershipInfo = adopted.Value;

        var current = OwnershipInfo;
        AddKeyedDomainEvent(() => new IterationAdoptedEvent(
            Id,
            Key,
            previous.Connector,
            previous.SystemId,
            previous.ExternalId,
            current.Connector!.Value,
            current.SystemId,
            current.ExternalId!,
            actor,
            timestamp));

        return Result.Success();
    }

    /// <summary>
    /// Raises the deletion event. The caller removes the iteration in the same save, which is what drains it.
    /// </summary>
    public void Delete(EventActor actor, Instant timestamp)
    {
        AddDomainEvent(new IterationDeletedEvent(Id, actor, timestamp));
    }

    /// <summary>
    /// Raises an event whose payload carries <see cref="Key"/>, which the first save assigns; a change made
    /// before it waits for the key. <paramref name="build"/> runs at that point, so capture what it reads.
    /// </summary>
    private void AddKeyedDomainEvent(Func<DomainEvent> build)
    {
        if (Key == 0)
            AddPostPersistenceAction(() => AddDomainEvent(build()));
        else
            AddDomainEvent(build());
    }

    /// <summary>
    /// Manager instance that exposes Upsert/Remove/Get APIs for external metadata.
    /// Example usage: <c>iteration.ExternalMetadataManager.Upsert("azdo.path", "/Team/Iteration")</c>
    /// </summary>
    public MetadataAccessor<KeyValueObjectMetadata> ExternalMetadataManager
        => new(() => Id, () => _externalMetadata);

    /// <summary>
    /// Creates a new Iteration instance.
    /// </summary>
    /// <param name="name"></param>
    /// <param name="type"></param>
    /// <param name="dateRange"></param>
    /// <param name="teamId"></param>
    /// <param name="ownershipInfo"></param>
    /// <param name="externalMetadata"></param>
    /// <param name="actor">Who is making the change, for the domain event this raises.</param>
    /// <param name="timestamp"></param>
    /// <returns></returns>
    public static Iteration Create(string name, IterationType type, IterationDateRange dateRange, Guid? teamId, OwnershipInfo ownershipInfo, List<KeyValueObjectMetadata> externalMetadata, EventActor actor, Instant timestamp)
    {
        var iteration = new Iteration(name, type, dateRange, teamId, ownershipInfo, externalMetadata);

        // Captured now, not when the action runs: the event records the iteration as created, so a caller
        // that changes it before the first save cannot rewrite the creation. Only Key waits for the save
        // that assigns it.
        var createdName = iteration.Name;
        var createdType = iteration.Type;
        var createdDateRange = iteration.DateRange;
        var createdTeamId = iteration.TeamId;

        iteration.AddPostPersistenceAction(() => iteration.AddDomainEvent(new IterationCreatedEventV3(
            iteration.Id,
            iteration.Key,
            createdName,
            createdType,
            createdDateRange,
            createdTeamId,
            actor,
            timestamp)));

        return iteration;
    }
}
