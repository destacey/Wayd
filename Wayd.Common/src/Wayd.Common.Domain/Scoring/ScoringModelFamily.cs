using System.Linq.Expressions;
using Ardalis.GuardClauses;
using CSharpFunctionalExtensions;
using NodaTime;
using Wayd.Common.Domain.Data;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Events.Scoring;
using Wayd.Common.Domain.Scoring.Enums;

namespace Wayd.Common.Domain.Scoring;

/// <summary>
/// A scoring model as users choose and see it: the name, description and lifecycle that portfolios and intake desks
/// are assigned, above the <see cref="Versions"/> that hold its definition. The family's <see cref="CurrentVersion"/>
/// is the one new scores are taken with.
/// </summary>
/// <remarks>
/// A family is Active until it is archived. It can be assigned only while Active and once a version has been
/// activated; archiving stops new assignments, and portfolios and desks already using it keep scoring with its
/// current version.
/// </remarks>
public sealed class ScoringModelFamily : BaseAuditableEntity, IHasIdAndKey
{
    private readonly List<ScoringModel> _versions = [];

    private ScoringModelFamily() { }

    private ScoringModelFamily(string name, string description)
    {
        Name = name;
        Description = description;
        State = ScoringModelFamilyState.Active;
    }

    /// <summary>
    /// The unique auto-generated key of the family. This is an alternate key to the Id.
    /// </summary>
    public int Key { get; private init; }

    /// <summary>
    /// The name of the scoring model (e.g., "Weighted Criteria Matrix", "WSJF").
    /// </summary>
    public string Name
    {
        get;
        private set => field = Guard.Against.NullOrWhiteSpace(value, nameof(Name)).Trim();
    } = default!;

    /// <summary>
    /// A description of the model's purpose and recommended use cases.
    /// </summary>
    public string Description
    {
        get;
        private set => field = Guard.Against.NullOrWhiteSpace(value, nameof(Description)).Trim();
    } = default!;

    /// <summary>
    /// Whether the family can still be assigned (Active) or no longer can (Archived).
    /// </summary>
    public ScoringModelFamilyState State { get; private set; }

    /// <summary>
    /// Advances with every change to the family, and with every change to which of its versions is current or
    /// drafted. A save compares it, so two changes made from the same reading cannot both land: activating a version
    /// while the family is archived, say, or two drafts created at once.
    /// </summary>
    public int Revision { get; private set; }

    /// <summary>
    /// Every version of the model, the draft and superseded ones included. A family always has at least one.
    /// </summary>
    public IReadOnlyCollection<ScoringModel> Versions => _versions.AsReadOnly();

    /// <summary>
    /// The family's one Active version, which new scores are taken with; null until a version is activated.
    /// Requires <see cref="Versions"/> to be loaded.
    /// </summary>
    public ScoringModel? CurrentVersion => LoadedVersions().SingleOrDefault(v => v.State == ScoringModelVersionState.Active);

    /// <summary>
    /// The family's Proposed version, if it has one. Requires <see cref="Versions"/> to be loaded.
    /// </summary>
    public ScoringModel? Draft => LoadedVersions().SingleOrDefault(v => v.State == ScoringModelVersionState.Proposed);

    /// <summary>
    /// The model's state as users see it. Requires <see cref="Versions"/> to be loaded; a query reads it with
    /// <see cref="InModelState"/>.
    /// </summary>
    public ScoringModelState ModelState => State == ScoringModelFamilyState.Archived
        ? ScoringModelState.Archived
        : CurrentVersion is not null ? ScoringModelState.Active : ScoringModelState.Proposed;

    /// <summary>
    /// Whether the family can be newly assigned to a portfolio or desk: Active, with an activated version.
    /// Requires <see cref="Versions"/> to be loaded.
    /// </summary>
    public bool IsAssignable => ModelState == ScoringModelState.Active;

    /// <summary>
    /// Selects the families whose <see cref="ModelState"/> is <paramref name="state"/>, in a form a query translates.
    /// </summary>
    public static Expression<Func<ScoringModelFamily, bool>> InModelState(ScoringModelState state) => state switch
    {
        ScoringModelState.Archived => f => f.State == ScoringModelFamilyState.Archived,
        ScoringModelState.Active => f => f.State == ScoringModelFamilyState.Active
            && f.Versions.Any(v => v.State == ScoringModelVersionState.Active),
        _ => f => f.State == ScoringModelFamilyState.Active
            && !f.Versions.Any(v => v.State == ScoringModelVersionState.Active),
    };

    /// <summary>
    /// Selects the families that can be newly assigned, in a form a query translates. See <see cref="IsAssignable"/>.
    /// </summary>
    public static Expression<Func<ScoringModelFamily, bool>> Assignable => InModelState(ScoringModelState.Active);

    /// <summary>
    /// Indicates whether the family can be deleted: only one that never had a version activated.
    /// Requires <see cref="Versions"/> to be loaded.
    /// </summary>
    public bool CanBeDeleted() => LoadedVersions().All(v => v.State == ScoringModelVersionState.Proposed);

    /// <summary>
    /// Updates the family's name and description. Allowed until the family is archived; a version's definition is
    /// untouched, so scores already taken stay comparable.
    /// </summary>
    public Result Update(string name, string description, EventActor actor, Instant timestamp)
    {
        if (State != ScoringModelFamilyState.Active)
        {
            return Result.Failure("Archived scoring models cannot be modified.");
        }

        // Compared after assignment, never against the arguments: the setters trim.
        var before = new ScoringModelFamilyDetails(Name, Description);

        Name = name;
        Description = description;

        var after = new ScoringModelFamilyDetails(Name, Description);
        if (before != after)
        {
            AddKeyedDomainEvent(() => new ScoringModelFamilyDetailsUpdatedEvent(Id, Key, after.Name, after.Description, before, actor, timestamp));
        }

        return Result.Success();
    }

    /// <summary>
    /// Archives the family, preventing it from being assigned. Requires an activated version, since a family that
    /// never had one is deleted instead, and no draft, which could never be activated afterwards. Existing scores and
    /// assignments are not affected. Requires <see cref="Versions"/> to be loaded.
    /// </summary>
    public Result Archive(EventActor actor, Instant timestamp)
    {
        if (State != ScoringModelFamilyState.Active || CurrentVersion is null)
        {
            return Result.Failure("Only active scoring models can be archived.");
        }

        if (Draft is not null)
        {
            return Result.Failure("Delete the scoring model's draft version before archiving it.");
        }

        State = ScoringModelFamilyState.Archived;

        AddKeyedDomainEvent(() => new ScoringModelFamilyArchivedEvent(Id, Key, actor, timestamp));

        return Result.Success();
    }

    /// <summary>
    /// Raises the deletion of the family and its draft, refusing a family that ever had a version activated.
    /// The caller removes the family and its versions in the same save, which is what drains the events.
    /// Requires <see cref="Versions"/> to be loaded.
    /// </summary>
    public Result Delete(EventActor actor, Instant timestamp)
    {
        if (!CanBeDeleted())
        {
            return Result.Failure("Only proposed scoring models can be deleted.");
        }

        foreach (var version in _versions)
        {
            var result = version.Delete(actor, timestamp);
            if (result.IsFailure)
            {
                return result;
            }
        }

        AddDomainEvent(new ScoringModelFamilyDeletedEvent(Id, Key, Name, actor, timestamp));

        return Result.Success();
    }

    /// <summary>
    /// Creates the next version as a proposed draft, copied from the current version so it can be revised without
    /// touching the scores taken with it. Refused on an archived family, before a version has been activated, and
    /// while a draft exists. Requires <see cref="Versions"/> to be loaded, with the current version's scales, levels,
    /// criteria and outputs.
    /// </summary>
    public Result<ScoringModel> CreateVersion(string? changeNote, EventActor actor, Instant timestamp)
    {
        if (State != ScoringModelFamilyState.Active)
        {
            return Result.Failure<ScoringModel>("Archived scoring models cannot have new versions.");
        }

        if (CurrentVersion is not { } current)
        {
            return Result.Failure<ScoringModel>("A scoring model needs an active version before a new one can be created; edit its draft instead.");
        }

        if (Draft is not null)
        {
            return Result.Failure<ScoringModel>("The scoring model already has a draft version.");
        }

        var version = ScoringModel.CreateNextVersion(this, current, _versions.Max(v => v.Version) + 1, changeNote, actor, timestamp);
        _versions.Add(version);
        Revision++;

        return Result.Success(version);
    }

    /// <summary>
    /// Activates the draft <paramref name="versionId"/>, making it the current version, and supersedes the version
    /// it replaces in the same change, so the family never has two. Refused on an archived family. Requires
    /// <see cref="Versions"/> to be loaded, with the draft's scales, levels, criteria and outputs.
    /// </summary>
    public Result ActivateVersion(Guid versionId, EventActor actor, Instant timestamp)
    {
        if (State != ScoringModelFamilyState.Active)
        {
            return Result.Failure("Archived scoring models cannot have a version activated.");
        }

        if (LoadedVersions().FirstOrDefault(v => v.Id == versionId) is not { } version)
        {
            return Result.Failure("The version does not belong to this scoring model.");
        }

        var previous = CurrentVersion;

        var activated = version.Activate(actor, timestamp);
        if (activated.IsFailure)
        {
            return activated;
        }

        if (previous is not null)
        {
            var superseded = previous.Supersede(version, actor, timestamp);
            if (superseded.IsFailure)
            {
                return superseded;
            }
        }

        Revision++;

        return Result.Success();
    }

    /// <summary>
    /// Raises the deletion of the draft <paramref name="versionId"/> and returns it for the caller to remove in the
    /// same save. A family whose only version is its draft is deleted instead, since a family always has a version.
    /// Requires <see cref="Versions"/> to be loaded.
    /// </summary>
    public Result<ScoringModel> DeleteVersion(Guid versionId, EventActor actor, Instant timestamp)
    {
        if (LoadedVersions().FirstOrDefault(v => v.Id == versionId) is not { } version)
        {
            return Result.Failure<ScoringModel>("The version does not belong to this scoring model.");
        }

        if (_versions.Count == 1)
        {
            return Result.Failure<ScoringModel>("This is the scoring model's only version; delete the scoring model instead.");
        }

        var deleted = version.Delete(actor, timestamp);
        if (deleted.IsFailure)
        {
            return Result.Failure<ScoringModel>(deleted.Error);
        }

        _versions.Remove(version);
        var (deletedId, deletedNumber) = (version.Id, version.Version);
        AddKeyedDomainEvent(() => new ScoringModelVersionDeletedEvent(Id, Key, deletedId, deletedNumber, actor, timestamp));

        return Result.Success(version);
    }

    /// <summary>
    /// The versions, refusing a family read without them: every family has at least one, so an empty collection
    /// means <see cref="Versions"/> was not loaded, and acting on it would treat the family as having none.
    /// </summary>
    private List<ScoringModel> LoadedVersions()
    {
        if (_versions.Count == 0)
        {
            throw new InvalidOperationException(
                $"Scoring model family {Id} was read without its versions. Include ScoringModelFamily.Versions before using them.");
        }

        return _versions;
    }

    /// <summary>
    /// Creates a scoring model family with its version 1 as a proposed draft, optionally with initial scales,
    /// criteria, and outputs. Criteria reference a scale by name (must match one of the supplied scales) or omit it
    /// for free numeric entry.
    /// </summary>
    /// <param name="name">The name of the scoring model.</param>
    /// <param name="description">A description of the model's purpose and use cases.</param>
    /// <param name="actor">Who created it.</param>
    /// <param name="timestamp">When it was created.</param>
    /// <param name="scales">Optional initial scales, each a name plus its ordered (label, value) levels.</param>
    /// <param name="criteria">Optional initial criteria, each as (name, token, description, weight, scaleName?).</param>
    /// <param name="outputs">Optional initial outputs, each as (name, token, formula, isPrimary).</param>
    public static ScoringModelFamily Create(
        string name,
        string description,
        EventActor actor,
        Instant timestamp,
        IEnumerable<(string Name, IEnumerable<(string Label, decimal Value)> Levels)>? scales = null,
        IEnumerable<(string Name, string Token, string? Description, decimal? Weight, string? ScaleName)>? criteria = null,
        IEnumerable<(string Name, string Token, string Formula, bool IsPrimary)>? outputs = null)
    {
        var family = new ScoringModelFamily(name, description);

        var firstVersion = ScoringModel.CreateFirstVersion(family, actor, timestamp, scales, criteria, outputs);
        family._versions.Add(firstVersion);

        // Captured now, not when the action runs: a caller may change the family before its first save.
        var (createdName, createdDescription, createdState, firstVersionId) = (family.Name, family.Description, family.State, firstVersion.Id);
        family.AddPostPersistenceAction(() => family.AddDomainEvent(new ScoringModelFamilyCreatedEvent(
            family.Id, family.Key, createdName, createdDescription, createdState, firstVersionId, actor, timestamp)));

        return family;
    }

    /// <summary>
    /// Records a change: advances <see cref="Revision"/>, and raises an event that carries <see cref="Key"/>, waiting
    /// for the first save to assign it.
    /// </summary>
    /// <remarks>
    /// The factory runs when the event is raised, so everything else it carries must be captured in locals by
    /// the caller — only Key may be read inside it.
    /// </remarks>
    private void AddKeyedDomainEvent(Func<DomainEvent> build)
    {
        Revision++;

        if (Key == 0)
            AddPostPersistenceAction(() => AddDomainEvent(build()));
        else
            AddDomainEvent(build());
    }
}
