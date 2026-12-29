using Ardalis.GuardClauses;
using CSharpFunctionalExtensions;
using NodaTime;
using Wayd.Common.Domain.Enums.ProductManagement;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Events.ProductManagement;
using Wayd.Common.Domain.StatusWorkflows;
using Wayd.Common.Domain.StatusWorkflows.Enums;

namespace Wayd.ProductManagement.Domain.Models;

/// <summary>
/// A versioned cut of one releasable product node — <c>Wayd API 4.12.0</c>. The artifact half of
/// delivery: what was built, at what version, and when scope froze.
/// </summary>
/// <remarks>
/// Describes what was cut, never where it went — rollout lives on <see cref="Deployment"/>. A version
/// with no deployment is a complete record, which is what makes version-first hand-entry workable.
/// <para>
/// Distinct from <see cref="Release"/>, which is what was announced to customers. A version answers
/// "what version of this one artifact?"; a release answers "what did we tell customers?". One release
/// commonly spans several versions, and a version may ship without ever being announced.
/// </para>
/// </remarks>
public sealed class Version : StatusTrackedEntity, IHasIdAndKey
{
    private Version() { }

    private Version(Guid productId, string number, string? name, LocalDate? targetDate, long? sequence)
    {
        ProductId = productId;
        Number = number;
        Name = name;
        TargetDate = targetDate;
        Sequence = sequence;
    }

    /// <inheritdoc/>
    public override string StatusOwnerType => ProductWorkflowOwners.Version.Key;

    /// <summary>
    /// The unique auto-generated key of the version. This is an alternate key to the Id.
    /// </summary>
    public int Key { get; private init; }

    /// <summary>
    /// The product node this version was cut against.
    /// </summary>
    public Guid ProductId { get; private init; }

    /// <summary>
    /// The product this version was cut against, when one is loaded.
    /// </summary>
    /// <remarks>
    /// For the read side only. Domain methods take the product name they need as an argument, so no
    /// invariant depends on this being loaded.
    /// </remarks>
    public Product? Product { get; private init; }

    /// <summary>
    /// The version as the organization writes it — <c>4.8.2</c>, <c>2026.08</c>, <c>v3-beta</c>,
    /// a build number, a git tag.
    /// </summary>
    /// <remarks>
    /// <strong>Free text, never parsed.</strong> Nothing may compare, sort, or extract meaning from this
    /// string; ordering comes from <see cref="ReleasedAt"/>, then <see cref="Sequence"/>.
    /// <para>
    /// Named <c>Number</c> rather than <c>Version</c> because C# forbids a member matching its type's
    /// name. It is still a version string, not a number, and is never parsed as one.
    /// </para>
    /// </remarks>
    public string Number
    {
        get;
        private set => field = Guard.Against.NullOrWhiteSpace(value, nameof(Number)).Trim();
    } = default!;

    /// <summary>
    /// An optional human name for the version, where a team gives one.
    /// </summary>
    public string? Name
    {
        get;
        private set => field = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    /// <summary>
    /// A manual ordering override, used only where chronology misleads.
    /// </summary>
    /// <remarks>
    /// Normally null; versions order by date. Exists for backports, where <c>4.7.5</c> shipping after
    /// <c>5.0.0</c> reads as newest by date. User-supplied, unlike <c>ProjectScore.Sequence</c>.
    /// </remarks>
    public long? Sequence { get; private set; }

    /// <summary>
    /// When the version is expected to ship. A date, because it is a plan rather than something that happened.
    /// </summary>
    public LocalDate? TargetDate { get; private set; }

    /// <summary>
    /// When scope was frozen — the build or tag that cut it. Set by <see cref="Cut"/>.
    /// </summary>
    public Instant? CutAt { get; private set; }

    /// <summary>
    /// When it actually shipped. Set by <see cref="MarkReleased"/>; the basis for release frequency.
    /// </summary>
    /// <remarks>
    /// Moments rather than dates, like <see cref="CutAt"/>: the source system records an instant, and only the
    /// viewer's zone decides which calendar day it fell on.
    /// </remarks>
    public Instant? ReleasedAt { get; private set; }

    /// <summary>
    /// Engineering notes for this version, authored by hand or generated — <c>Bumped Npgsql to 9.0.2</c>.
    /// </summary>
    /// <remarks>
    /// Distinct from <see cref="Release.Notes"/>, which is what customers are told. The same shipment
    /// is described twice on purpose: the two audiences want different facts, and collapsing them
    /// would force one of the two to be written for the wrong reader.
    /// </remarks>
    public string? Notes
    {
        get;
        private set => field = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    /// <summary>
    /// Updates the version number, name, notes or ordering sequence.
    /// </summary>
    /// <remarks>
    /// Raises nothing when every value already matches. Compares after assignment because the setters trim.
    /// </remarks>
    public Result UpdateDetails(string number, string? name, string? notes, long? sequence, EventActor actor, Instant timestamp)
    {
        var previous = (Number, Name, Notes, Sequence);

        Number = number;
        Name = name;
        Notes = notes;
        Sequence = sequence;

        if ((Number, Name, Notes, Sequence) == previous)
        {
            return Result.Success();
        }

        var productId = ProductId;
        var updatedNumber = Number;
        var updatedName = Name;
        var updatedSequence = Sequence;

        RaiseWhenKeyed(() => new VersionDetailsUpdatedEvent(
            Id, Key, productId, updatedNumber, updatedName, updatedSequence, actor, timestamp));

        return Result.Success();
    }

    /// <summary>
    /// Moves the target date.
    /// </summary>
    public Result MoveTargetDate(LocalDate? targetDate, string productName, EventActor actor, Instant timestamp)
    {
        if (StatusCategory is StatusCategory.Done or StatusCategory.Removed)
        {
            return Result.Failure("A released or withdrawn version cannot have its target date moved.");
        }

        if (targetDate == TargetDate)
        {
            return Result.Success();
        }

        var fromTargetDate = TargetDate;
        TargetDate = targetDate;

        AddDomainEvent(new VersionTargetDateMovedEvent(Id, Key, ProductId, productName, Number, fromTargetDate, targetDate, actor, timestamp));

        return Result.Success();
    }

    /// <summary>
    /// Freezes scope and marks the version ready to ship.
    /// </summary>
    /// <param name="readyStatus">
    /// The workflow status aliased <see cref="ProductStatusAlias.Ready"/>, resolved by the caller.
    /// </param>
    /// <remarks>
    /// Cutting is an artifact act and lives only here. A <see cref="Release"/> is announced, never cut —
    /// there is nothing to freeze scope on, because its scope is whichever versions it carries.
    /// </remarks>
    public Result Cut(Instant cutAt, StatusRef readyStatus, string productName, EventActor actor, Instant timestamp)
    {
        Guard.Against.Null(readyStatus, nameof(readyStatus));

        if (CutAt is not null)
        {
            return Result.Failure("This version has already been cut.");
        }

        if (StatusCategory is StatusCategory.Done or StatusCategory.Removed)
        {
            return Result.Failure("A released or withdrawn version cannot be cut.");
        }

        var applied = ApplyStatus(readyStatus, actor, timestamp);
        if (applied.IsFailure)
        {
            return applied;
        }

        CutAt = cutAt;

        var productId = ProductId;
        var number = Number;
        var statusId = StatusId;

        RaiseWhenKeyed(() => new VersionCutEventV2(
            Id, Key, productId, productName, number, cutAt, statusId, actor, timestamp));

        return Result.Success();
    }

    /// <summary>
    /// Records that the version shipped.
    /// </summary>
    /// <param name="releasedStatus">
    /// The workflow status aliased <see cref="ProductStatusAlias.Released"/>, resolved by the caller.
    /// </param>
    public Result MarkReleased(Instant releasedAt, StatusRef releasedStatus, string productName, EventActor actor, Instant timestamp)
    {
        Guard.Against.Null(releasedStatus, nameof(releasedStatus));

        if (ReleasedAt is not null)
        {
            return Result.Failure("This version has already been released.");
        }

        if (StatusCategory == StatusCategory.Removed)
        {
            return Result.Failure("A withdrawn version cannot be released.");
        }

        if (CutAt is not null && releasedAt < CutAt)
        {
            return Result.Failure("A version cannot be released before it was cut.");
        }

        var applied = ApplyStatus(releasedStatus, actor, timestamp);
        if (applied.IsFailure)
        {
            return applied;
        }

        ReleasedAt = releasedAt;

        var productId = ProductId;
        var number = Number;
        var statusId = StatusId;

        RaiseWhenKeyed(() => new VersionReleasedEventV2(
            Id, Key, productId, productName, number, releasedAt, statusId, actor, timestamp));

        return Result.Success();
    }

    /// <summary>
    /// Records that a version marked as shipped did not in fact ship, moving it back.
    /// </summary>
    /// <param name="toStatus">
    /// The status to return to: the one aliased <see cref="ProductStatusAlias.Ready"/> where the
    /// version was cut, otherwise its workflow's initial status. Resolved by the caller.
    /// </param>
    /// <remarks>
    /// This is not a withdrawal. Withdrawing says a real shipment was pulled; reverting says the
    /// shipment never happened and the record was wrong. Recording the first as the second leaves an
    /// append-only history asserting a withdrawal nobody performed, which is exactly what a reader
    /// later relies on being true.
    /// <para>
    /// The released moment goes with the status, because the two are one fact. A reason is required:
    /// unlike a date correction, this contradicts something the history already asserts, so the record
    /// has to say why.
    /// </para>
    /// </remarks>
    public Result RevertRelease(StatusRef toStatus, string reason, string productName, EventActor actor, Instant timestamp)
    {
        Guard.Against.Null(toStatus, nameof(toStatus));

        if (ReleasedAt is null)
        {
            return Result.Failure("This version has not been released, so there is nothing to revert.");
        }

        if (StatusCategory == StatusCategory.Removed)
        {
            return Result.Failure("A withdrawn version cannot be reverted. Its status is already terminal.");
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            return Result.Failure("A reason is required to revert a version.");
        }

        var applied = ApplyStatus(toStatus, actor, timestamp, reason);
        if (applied.IsFailure)
        {
            return applied;
        }

        var fromReleasedAt = ReleasedAt;
        ReleasedAt = null;

        AddDomainEvent(new VersionRevertedEventV2(
            Id, Key, ProductId, productName, Number, fromReleasedAt.Value, reason.Trim(), StatusId, actor, timestamp));

        return Result.Success();
    }

    /// <summary>
    /// Corrects the recorded target date and cut and released moments without moving the version's status.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <see cref="Cut"/> and <see cref="MarkReleased"/> assert that something happened, so each sets a
    /// moment and applies a status together and refuses to run twice. Neither can fix a value entered
    /// wrongly. Without this, the only route to a corrected released moment is to withdraw the version
    /// and release it again, which writes two status transitions that never happened into an
    /// append-only history.
    /// </para>
    /// <para>
    /// A correction says what was written down was wrong, not that the version moved, so status is
    /// left alone. Values may be added as well as changed: a version can be marked released without
    /// ever being cut — historical import depends on it — so a cut moment discovered later is a
    /// correction, not a lifecycle step.
    /// </para>
    /// <para>
    /// The target date and cut moment may also be cleared, because each is only a record of something
    /// written down. The released moment is the exception: emptying it on a released record would leave
    /// the status contradicting the record. Recording that a version did not in fact ship is
    /// <see cref="RevertRelease"/>'s job, which moves the status to match.
    /// </para>
    /// <para>
    /// The one ordering rule that survives is real: a version cannot ship before it was cut.
    /// </para>
    /// </remarks>
    public Result CorrectDates(
        LocalDate? targetDate,
        Instant? cutAt,
        Instant? releasedAt,
        string productName,
        EventActor actor,
        Instant timestamp)
    {
        if (StatusCategory == StatusCategory.Removed)
        {
            return Result.Failure("A withdrawn version cannot have its dates corrected.");
        }

        // A caller correcting other dates can omit the released moment without meaning to remove it, so the
        // message leads with resending it; reverting is right only when the version really did not ship.
        if (releasedAt is null && ReleasedAt is not null)
        {
            return Result.Failure(
                "A released version cannot have its released moment removed. Send the released moment with the correction; revert the version only if it did not ship.");
        }

        if (cutAt is not null && releasedAt is not null && releasedAt < cutAt)
        {
            return Result.Failure("A version cannot be released before it was cut.");
        }

        if (targetDate == TargetDate && cutAt == CutAt && releasedAt == ReleasedAt)
        {
            return Result.Success();
        }

        var fromTargetDate = TargetDate;
        var fromCutAt = CutAt;
        var fromReleasedAt = ReleasedAt;
        TargetDate = targetDate;
        CutAt = cutAt;
        ReleasedAt = releasedAt;

        AddDomainEvent(new VersionDatesCorrectedEventV2(
            Id, Key, ProductId, productName, Number,
            fromTargetDate, targetDate, fromCutAt, cutAt, fromReleasedAt, releasedAt, actor, timestamp));

        return Result.Success();
    }

    /// <summary>
    /// Records that the version is being deleted. Removing it, its status history and its deployments
    /// is the caller's.
    /// </summary>
    /// <remarks>
    /// Allowed in any state. Withdrawing remains the everyday way out, because it keeps what was cut.
    /// </remarks>
    public void Delete(EventActor actor, Instant timestamp) =>
        AddDomainEvent(new VersionDeletedEvent(Id, Key, ProductId, Number, actor, timestamp));

    /// <summary>
    /// Pulls the version after it was cut. Phase one's failure proxy.
    /// </summary>
    /// <param name="withdrawnStatus">
    /// The workflow status aliased <see cref="ProductStatusAlias.Withdrawn"/>, resolved by the caller.
    /// </param>
    public Result Withdraw(string? reason, StatusRef withdrawnStatus, string productName, EventActor actor, Instant timestamp)
    {
        Guard.Against.Null(withdrawnStatus, nameof(withdrawnStatus));

        if (StatusCategory == StatusCategory.Removed)
        {
            return Result.Failure("This version has already been withdrawn.");
        }

        var applied = ApplyStatus(withdrawnStatus, actor, timestamp, reason);
        if (applied.IsFailure)
        {
            return applied;
        }

        AddDomainEvent(new VersionWithdrawnEvent(Id, Key, ProductId, productName, Number, reason?.Trim(), StatusId, actor, timestamp));

        return Result.Success();
    }

    /// <summary>
    /// Raises the event now, or once the save assigns <see cref="Key"/> when the version is not yet persisted —
    /// the import walks a version it has just planned to its shipped status, and an event raised before the first save would carry
    /// Key 0 and precede <see cref="VersionPlannedEvent"/>. <paramref name="createEvent"/> runs at that point, so every
    /// value it reads other than <see cref="Key"/> and <see cref="Id"/> must be captured before the call.
    /// </summary>
    private void RaiseWhenKeyed(Func<DomainEvent> createEvent)
    {
        if (Key == 0)
        {
            AddPostPersistenceAction(() => AddDomainEvent(createEvent()));
        }
        else
        {
            AddDomainEvent(createEvent());
        }
    }

    /// <summary>
    /// Cuts a version against a product node.
    /// </summary>
    /// <param name="isProductReleasable">
    /// Whether the product's type permits versions. Supplied by the caller, which owns the type lookup.
    /// </param>
    public static Result<Version> Create(
        Guid productId,
        string number,
        string? name,
        LocalDate? targetDate,
        long? sequence,
        bool isProductReleasable,
        StatusRef initialStatus,
        string productName,
        EventActor actor,
        Instant timestamp)
    {
        Guard.Against.Default(productId, nameof(productId));
        Guard.Against.Null(initialStatus, nameof(initialStatus));

        if (!isProductReleasable)
        {
            return Result.Failure<Version>("Versions cannot be cut against this product's type.");
        }

        var version = new Version(productId, number, name, targetDate, sequence);
        version.ApplyStatus(initialStatus, actor, timestamp);

        // Deferred because Key is database-generated: an event raised here would carry Key 0. Every
        // other value is captured now rather than read when the action runs, so the event records the
        // version as planned even where a caller — the import, walking a version to its shipped status —
        // moves it on before the first save.
        var createdProductId = version.ProductId;
        var createdNumber = version.Number;
        var createdName = version.Name;
        var createdTargetDate = version.TargetDate;
        var createdStatusId = version.StatusId;
        var createdStatusCategory = version.StatusCategory;

        version.AddPostPersistenceAction(() => version.AddDomainEvent(new VersionPlannedEvent(
            version.Id,
            version.Key,
            createdProductId,
            productName,
            createdNumber,
            createdName,
            createdTargetDate,
            createdStatusId,
            createdStatusCategory,
            actor,
            timestamp)));

        return Result.Success(version);
    }
}
