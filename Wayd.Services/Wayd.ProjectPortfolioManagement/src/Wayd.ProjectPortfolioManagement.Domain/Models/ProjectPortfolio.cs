using Ardalis.GuardClauses;
using CSharpFunctionalExtensions;
using Wayd.Common.Domain.Events.ProjectPortfolioManagement;
using Wayd.Common.Domain.Models.ProjectPortfolioManagement;
using Wayd.Common.Domain.Scoring;
using Wayd.Common.Domain.Scoring.Enums;
using Wayd.ProjectPortfolioManagement.Domain.Enums;
using Wayd.ProjectPortfolioManagement.Domain.Models.Authorization;
using Wayd.ProjectPortfolioManagement.Domain.Models.StrategicInitiatives;
using NodaTime;
using Wayd.Common.Domain.Events;

namespace Wayd.ProjectPortfolioManagement.Domain.Models;

/// <summary>
/// Represents a collection of projects or programs that are managed together to achieve strategic results.
/// </summary>
public sealed class ProjectPortfolio : BaseAuditableEntity, IHasIdAndKey
{
    private const string UnauthorizedManageActorError =
        "You are not authorized to manage this portfolio. Portfolio Owners and Managers may.";
    private const string ReadOnlyErrorMessage = "Project Portfolio is readonly and cannot be updated.";

    private readonly HashSet<RoleAssignment<ProjectPortfolioRole>> _roles = [];
    private readonly HashSet<Program> _programs = [];
    private readonly HashSet<Project> _projects = [];
    private readonly HashSet<StrategicInitiative> _strategicInitiatives = [];

    private ProjectPortfolio() { }

    private ProjectPortfolio(string name, string description, ProjectPortfolioStatus status, Dictionary<ProjectPortfolioRole, HashSet<Guid>>? roles = null, FlexibleDateRange? dateRange = null)
    {
        if (status is ProjectPortfolioStatus.Active or ProjectPortfolioStatus.OnHold && dateRange?.Start is null)
        {
            throw new InvalidOperationException("An active or on hold portfolio must have a start date.");
        }

        if (status is ProjectPortfolioStatus.Closed or ProjectPortfolioStatus.Archived && (dateRange?.Start is null || dateRange?.End is null))
        {
            throw new InvalidOperationException("A closed or archived portfolio must have a start and end date.");
        }

        Name = name;
        Description = description;
        Status = status;
        DateRange = dateRange;

        _roles = roles?
            .SelectMany(r => r.Value
                .Select(e => new RoleAssignment<ProjectPortfolioRole>(Id, r.Key, e)))
            .ToHashSet()
            ?? [];
    }

    /// <summary>
    /// The unique key of the portfolio.  This is an alternate key to the Id.
    /// </summary>
    public int Key { get; private init; }

    /// <summary>
    /// The name of the portfolio.
    /// </summary>
    public string Name
    {
        get;
        private set => field = Guard.Against.NullOrWhiteSpace(value, nameof(Name)).Trim();
    } = default!;

    /// <summary>
    /// A detailed description of the portfolio’s purpose.
    /// </summary>
    public string Description
    {
        get;
        private set => field = Guard.Against.NullOrWhiteSpace(value, nameof(Description)).Trim();
    } = default!;

    /// <summary>
    /// The status of the portfolio.
    /// </summary>
    public ProjectPortfolioStatus Status { get; private set; }

    /// <summary>
    /// The roles associated with the portfolio.
    /// </summary>
    public IReadOnlyCollection<RoleAssignment<ProjectPortfolioRole>> Roles => _roles;

    /// <summary>
    /// The date range defining the portfolio’s lifecycle.
    /// </summary>
    public FlexibleDateRange? DateRange { get; private set; }

    /// <summary>
    /// The programs associated with this portfolio.
    /// </summary>
    public IReadOnlyCollection<Program> Programs => _programs;

    /// <summary>
    /// The projects associated with this portfolio.
    /// </summary>
    public IReadOnlyCollection<Project> Projects => _projects;

    /// <summary>
    /// The strategic initiatives associated with this portfolio.
    /// </summary>
    public IReadOnlyCollection<StrategicInitiative> StrategicInitiatives => _strategicInitiatives;

    /// <summary>
    /// The ID of the scoring model the portfolio's projects are scored with. Null when scoring is not
    /// enabled for the portfolio. Assigning a model enables project scoring across the portfolio.
    /// </summary>
    public Guid? ScoringModelId { get; private set; }

    /// <summary>
    /// The scoring model assigned to the portfolio, if any.
    /// </summary>
    public ScoringModel? ScoringModel { get; private set; }

    /// <summary>
    /// Indicates whether the portfolio is readonly.
    /// </summary>
    public bool IsActive => Status is ProjectPortfolioStatus.Active or ProjectPortfolioStatus.OnHold;

    /// <summary>
    /// Indicates whether the portfolio is readonly.
    /// </summary>
    public bool IsReadOnly => Status is ProjectPortfolioStatus.Archived;

    /// <summary>
    /// Indicates whether the portfolio can be deleted.
    /// </summary>
    /// <returns></returns>
    public bool CanBeDeleted() => Status is ProjectPortfolioStatus.Proposed;

    /// <summary>
    /// Raises the deletion event on behalf of an actor who must be authorized to manage the portfolio. The caller
    /// removes the portfolio in the same save, which is what drains it.
    /// </summary>
    /// <param name="actor">The acting employee and their administrator standing.</param>
    /// <param name="timestamp">When the portfolio was deleted.</param>
    public Result Delete(PpmActor actor, Instant timestamp)
    {
        if (!CanManagePortfolio(actor))
        {
            return Result.Failure(UnauthorizedManageActorError);
        }

        if (!CanBeDeleted())
        {
            return Result.Failure("Only proposed portfolios can be deleted.");
        }

        AddDomainEvent(new ProjectPortfolioDeletedEvent(Id, Key, Name, actor.ToEventActor(), timestamp));

        return Result.Success();
    }

    /// <summary>
    /// Read-side authorization predicate: returns true if the given actor may manage this portfolio.
    /// A portfolio has no parent, so only Owner/Manager on the portfolio itself qualifies — or the
    /// domain-wide PPM administrator grant. Sponsors are intentionally excluded — they fund and
    /// oversee but don't run delivery, matching <see cref="Project.CanManageProject(PpmActor, ProjectAncestryRoles)"/>.
    ///
    /// Because a newly created portfolio has no ancestor to inherit leadership from, the administrator
    /// grant is the only way to seed its first Owner.
    /// </summary>
    /// <param name="actor">The acting employee and their administrator standing.</param>
    /// <returns>True if the actor may manage the portfolio; otherwise, false.</returns>
    public bool CanManagePortfolio(PpmActor actor)
    {
        Guard.Against.Null(actor, nameof(actor));

        return actor.IsPpmAdministrator
            || _roles.Any(r => r.EmployeeId == actor.EmployeeId && r.Role is ProjectPortfolioRole.Owner or ProjectPortfolioRole.Manager);
    }

    /// <summary>
    /// Updates the portfolio details on behalf of an actor who must be authorized to manage it.
    /// </summary>
    /// <param name="actor">The acting employee and their administrator standing.</param>
    /// <param name="name">The new name.</param>
    /// <param name="description">The new description.</param>
    /// <param name="timestamp">The timestamp indicating when the update occurred.</param>
    public Result UpdateDetails(PpmActor actor, string name, string description, Instant timestamp)
    {
        if (!CanManagePortfolio(actor))
        {
            return Result.Failure(UnauthorizedManageActorError);
        }

        if (IsReadOnly)
        {
            return Result.Failure(ReadOnlyErrorMessage);
        }

        // Compared after assignment, never against the arguments: the setters normalise, so a caller
        // passing "Growth " where "Growth" is stored has changed nothing.
        var before = new ProjectPortfolioDetails(Name, Description);

        Name = name;
        Description = description;

        if (before != new ProjectPortfolioDetails(Name, Description))
        {
            AddDomainEvent(new ProjectPortfolioDetailsUpdatedEvent(
                Id, Key, Name, Description, before, actor.ToEventActor(), timestamp));
        }

        return Result.Success();
    }

    /// <summary>
    /// Replaces the portfolio's role assignments on behalf of an actor who must be authorized to manage it.
    /// </summary>
    /// <param name="actor">The acting employee and their administrator standing.</param>
    /// <param name="updatedRoles">The replacement role assignments.</param>
    /// <param name="timestamp">The timestamp indicating when the change occurred.</param>
    public Result UpdateRoles(PpmActor actor, Dictionary<ProjectPortfolioRole, HashSet<Guid>> updatedRoles, Instant timestamp)
    {
        if (!CanManagePortfolio(actor))
        {
            return Result.Failure(UnauthorizedManageActorError);
        }

        if (IsReadOnly)
        {
            return Result.Failure(ReadOnlyErrorMessage);
        }

        var before = RoleMap();

        var result = RoleManager.UpdateRoles(_roles, Id, updatedRoles);
        if (result.IsFailure)
        {
            return result;
        }

        var after = RoleMap();
        var (added, removed) = RoleManager.Diff(before, after);
        if (added.Length > 0 || removed.Length > 0)
        {
            AddDomainEvent(new ProjectPortfolioRolesChangedEvent(Id, Key, added, removed, after, actor.ToEventActor(), timestamp));
        }

        return result;
    }

    private Dictionary<int, Guid[]> RoleMap() => RoleManager.ToRoleMap(_roles);

    #region Scoring

    /// <summary>
    /// Assigns an active scoring model to the portfolio, enabling its projects to be scored. Existing
    /// project scores are unaffected — they retain their own frozen model reference.
    /// </summary>
    /// <param name="model">The scoring model to assign. Must be in the Active state.</param>
    /// <param name="actor">The acting employee and their administrator standing.</param>
    /// <param name="timestamp">The timestamp indicating when the assignment occurred.</param>
    public Result AssignScoringModel(ScoringModel model, PpmActor actor, Instant timestamp)
    {
        Guard.Against.Null(model, nameof(model));

        if (!CanManagePortfolio(actor))
        {
            return Result.Failure(UnauthorizedManageActorError);
        }

        if (IsReadOnly)
        {
            return Result.Failure(ReadOnlyErrorMessage);
        }

        if (model.State != ScoringModelState.Active)
        {
            return Result.Failure("Only active scoring models can be assigned to a portfolio.");
        }

        if (ScoringModelId == model.Id)
        {
            return Result.Success();
        }

        var previous = CurrentScoringModel();
        ScoringModelId = model.Id;
        ScoringModel = model;

        RaiseScoringModelChanged(previous, model, actor, timestamp);

        return Result.Success();
    }

    /// <summary>
    /// Clears the portfolio's assigned scoring model, disabling new project scoring. Existing project
    /// scores are unaffected.
    /// </summary>
    /// <param name="actor">The acting employee and their administrator standing.</param>
    /// <param name="timestamp">The timestamp indicating when the model was cleared.</param>
    public Result ClearScoringModel(PpmActor actor, Instant timestamp)
    {
        if (!CanManagePortfolio(actor))
        {
            return Result.Failure(UnauthorizedManageActorError);
        }

        if (IsReadOnly)
        {
            return Result.Failure(ReadOnlyErrorMessage);
        }

        if (ScoringModelId is null)
        {
            return Result.Success();
        }

        var previous = CurrentScoringModel();
        ScoringModelId = null;
        ScoringModel = null;

        RaiseScoringModelChanged(previous, null, actor, timestamp);

        return Result.Success();
    }

    /// <summary>
    /// The assigned scoring model, which the scoring-model event names as the one being replaced.
    /// </summary>
    /// <remarks>
    /// Throws rather than returning null when a model is assigned but was not loaded: the portfolio has to
    /// be read with <c>.Include(p =&gt; p.ScoringModel)</c> before its model changes, and without this a
    /// missing include would publish the replaced model with a silently null name.
    /// </remarks>
    private ScoringModel? CurrentScoringModel()
    {
        if (ScoringModelId is null)
        {
            return null;
        }

        if (ScoringModel is null || ScoringModel.Id != ScoringModelId)
        {
            throw new InvalidOperationException(
                $"Portfolio {Id} has scoring model {ScoringModelId} assigned, but it was not loaded. " +
                "Include ProjectPortfolio.ScoringModel before changing it.");
        }

        return ScoringModel;
    }

    /// <summary>
    /// Records the move between models; a null on either side means the portfolio had, or now has, none.
    /// </summary>
    private void RaiseScoringModelChanged(ScoringModel? previous, ScoringModel? current, PpmActor actor, Instant timestamp) =>
        AddDomainEvent(new ProjectPortfolioScoringModelChangedEvent(
            Id, Key, previous?.Id, previous?.Name, current?.Id, current?.Name, actor.ToEventActor(), timestamp));

    #endregion Scoring

    #region Ranking

    // Whole-number spacing used by a rebalance. Fractional values appear between these as projects
    // are dragged; a rebalance squeezes everything back to clean multiples. The wide step leaves
    // generous float headroom for inserts between rebalances.
    private const double RankStart = 1000d;
    private const double RankStep = 1000d;

    /// <summary>
    /// Whether the actor may rank this portfolio's projects. Identical to
    /// <see cref="CanManagePortfolio"/> — portfolio Owner or Manager, or the domain-wide PPM administrator
    /// grant — because ranking is one of the portfolio's management actions. Surfaced so the API can hint
    /// action availability; enforced inside the ranking methods so no path bypasses it.
    /// </summary>
    /// <param name="actor">The acting employee and their administrator standing.</param>
    public bool CanManageRanking(PpmActor actor) => CanManagePortfolio(actor);

    /// <summary>
    /// Places the ordered <paramref name="orderedProjectIds"/> between two ranked anchors, assigning
    /// each a fractional rank. Either anchor may be null (drop at the top/bottom of the ranking); at
    /// least one must be supplied. Both anchors must already be ranked. Any other portfolio projects
    /// whose rank falls strictly between the anchors — including closed ones the caller can't see —
    /// are folded into the span so they keep distinct slots (no collision). The client owns the
    /// order; this method owns the values.
    /// </summary>
    public Result MoveProjectRanks(
        PpmActor actor,
        IReadOnlyList<Guid> orderedProjectIds,
        Guid? afterProjectId,
        Guid? beforeProjectId)
    {
        if (IsReadOnly)
        {
            return Result.Failure(ReadOnlyErrorMessage);
        }

        if (!CanManageRanking(actor))
        {
            return Result.Failure("You are not authorized to rank this portfolio's projects.");
        }

        if (orderedProjectIds is null || orderedProjectIds.Count == 0)
        {
            return Result.Failure("At least one project must be supplied.");
        }

        if (afterProjectId is null && beforeProjectId is null)
        {
            return Result.Failure("At least one anchor must be supplied.");
        }

        if (orderedProjectIds.Distinct().Count() != orderedProjectIds.Count)
        {
            return Result.Failure("The batch contains duplicate projects.");
        }

        foreach (var id in orderedProjectIds)
        {
            if (_projects.All(p => p.Id != id))
            {
                return Result.Failure($"Project {id} does not belong to this portfolio.");
            }
        }

        if (afterProjectId.HasValue && orderedProjectIds.Contains(afterProjectId.Value))
        {
            return Result.Failure("An anchor cannot also be in the batch.");
        }

        if (beforeProjectId.HasValue && orderedProjectIds.Contains(beforeProjectId.Value))
        {
            return Result.Failure("An anchor cannot also be in the batch.");
        }

        Project? after = null;
        if (afterProjectId.HasValue)
        {
            after = _projects.SingleOrDefault(p => p.Id == afterProjectId.Value);
            if (after is null)
            {
                return Result.Failure("The 'after' anchor does not belong to this portfolio.");
            }
        }

        Project? before = null;
        if (beforeProjectId.HasValue)
        {
            before = _projects.SingleOrDefault(p => p.Id == beforeProjectId.Value);
            if (before is null)
            {
                return Result.Failure("The 'before' anchor does not belong to this portfolio.");
            }
        }

        if (after is not null && before is not null && after.Rank >= before.Rank)
        {
            return Result.Failure("The 'after' anchor must rank above the 'before' anchor.");
        }

        // Absent anchor = open end (drop at top/bottom); a present anchor always carries a rank.
        double? lower = after?.Rank;
        double? upper = before?.Rank;

        // Fold in any other projects sitting strictly within the anchor span (including closed ones
        // the client never saw) so they keep distinct slots and nothing collides. They sort after the
        // moved batch within the span.
        var hidden = _projects
            .Where(p => !orderedProjectIds.Contains(p.Id)
                && (lower is null || p.Rank > lower)
                && (upper is null || p.Rank < upper))
            .OrderBy(p => p.Rank)
            .Select(p => p.Id);

        var sequence = orderedProjectIds.Concat(hidden).ToList();

        AssignSpan(sequence, lower, upper);

        return Result.Success();
    }

    /// <summary>
    /// Re-establishes a clean, gap-free, whole-number ranking across the entire portfolio. Ranked
    /// projects (including closed ones) keep their relative order, renumbered from
    /// <see cref="RankStart"/> by <see cref="RankStep"/>; then unranked projects, ordered by name,
    /// continue the sequence. This bootstraps ranking when nothing is ranked yet and is also run
    /// periodically to remove fractional drift and gaps left by closed projects.
    /// </summary>
    /// <param name="actor">
    /// The acting employee and their administrator standing. Pass <see cref="PpmActor.System"/> for
    /// system-initiated maintenance (e.g. a scheduled rebalance), where there is no human actor — the
    /// application layer is responsible for only using it in a trusted system context.
    /// </param>
    public Result RebalanceRanks(PpmActor actor)
    {
        if (IsReadOnly)
        {
            return Result.Failure(ReadOnlyErrorMessage);
        }

        if (!CanManageRanking(actor))
        {
            return Result.Failure("You are not authorized to rank this portfolio's projects.");
        }

        // Every project is ranked, so this simply re-spaces them by their current rank (name as a
        // stable tiebreak for any equal values) back onto clean whole-number multiples of RankStep.
        var ordered = _projects
            .OrderBy(p => p.Rank)
            .ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase);

        var value = RankStart;
        foreach (var project in ordered)
        {
            project.SetRank(value);
            value += RankStep;
        }

        return Result.Success();
    }

    // Distributes the ordered sequence of project ids into distinct, monotonic ranks.
    //  - Both bounds (between two anchors): evenly divide the gap, strictly between them:
    //      rank_i = lower + (upper - lower) * (i + 1) / (n + 1)
    //  - Top drop (only an upper bound): subdivide toward zero so ranks stay positive:
    //      rank_i = upper * (i + 1) / (n + 1)   (e.g. top 1000 -> 500 -> 250)
    //  - Bottom drop (only a lower bound): step outward by RankStep below the anchor.
    // TODO future: repeated dense inserts into one gap shrink the spacing; a rebalance is the cure.
    private void AssignSpan(IReadOnlyList<Guid> sequence, double? lower, double? upper)
    {
        var count = sequence.Count;

        for (var i = 0; i < count; i++)
        {
            var project = _projects.Single(p => p.Id == sequence[i]);
            double rank;

            if (lower is not null && upper is not null)
            {
                rank = lower.Value + (upper.Value - lower.Value) * (i + 1) / (count + 1);
            }
            else if (upper is not null)
            {
                // Dropped at the top: subdivide toward zero (virtual lower bound of 0) so ranks stay
                // positive and never march into negative space — e.g. top 1000 -> 500 -> 250.
                rank = upper.Value * (i + 1) / (count + 1);
            }
            else
            {
                // Dropped at the bottom: place the batch just below the lower anchor, ascending.
                rank = lower!.Value + (i + 1) * RankStep;
            }

            project.SetRank(rank);
        }
    }

    #endregion Ranking

    #region Lifecycle

    /// <summary>
    /// Activates the portfolio on behalf of an actor who must be authorized to manage it.
    /// </summary>
    /// <param name="actor">The acting employee and their administrator standing.</param>
    /// <param name="startDate">The date the portfolio becomes active.</param>
    /// <param name="timestamp">The timestamp indicating when the transition occurred.</param>
    public Result Activate(PpmActor actor, LocalDate startDate, Instant timestamp)
    {
        if (!CanManagePortfolio(actor))
        {
            return Result.Failure(UnauthorizedManageActorError);
        }

        Guard.Against.Null(startDate, nameof(startDate));

        if (Status != ProjectPortfolioStatus.Proposed)
        {
            return Result.Failure("Only proposed portfolios can be activated.");
        }

        DateRange = new FlexibleDateRange(startDate);
        ChangeStatus(ProjectPortfolioStatus.Active, actor, timestamp);

        return Result.Success();
    }

    /// <summary>
    /// Puts the portfolio on hold on behalf of an actor who must be authorized to manage it.
    /// </summary>
    /// <param name="actor">The acting employee and their administrator standing.</param>
    /// <param name="timestamp">The timestamp indicating when the transition occurred.</param>
    public Result Pause(PpmActor actor, Instant timestamp)
    {
        if (!CanManagePortfolio(actor))
        {
            return Result.Failure(UnauthorizedManageActorError);
        }

        if (Status != ProjectPortfolioStatus.Active)
        {
            return Result.Failure("Only active portfolios can be put on hold.");
        }

        ChangeStatus(ProjectPortfolioStatus.OnHold, actor, timestamp);

        return Result.Success();
    }

    /// <summary>
    /// Resumes an on-hold portfolio on behalf of an actor who must be authorized to manage it.
    /// </summary>
    /// <param name="actor">The acting employee and their administrator standing.</param>
    /// <param name="timestamp">The timestamp indicating when the transition occurred.</param>
    public Result Resume(PpmActor actor, Instant timestamp)
    {
        if (!CanManagePortfolio(actor))
        {
            return Result.Failure(UnauthorizedManageActorError);
        }

        if (Status != ProjectPortfolioStatus.OnHold)
        {
            return Result.Failure("Only portfolios on hold can be resumed.");
        }

        ChangeStatus(ProjectPortfolioStatus.Active, actor, timestamp);

        return Result.Success();
    }

    /// <summary>
    /// Closes the portfolio on behalf of an actor who must be authorized to manage it. Refused while any program or
    /// project is open; needs <see cref="Programs"/> and <see cref="Projects"/> loaded.
    /// </summary>
    /// <param name="actor">The acting employee and their administrator standing.</param>
    /// <param name="endDate">The date the portfolio closes.</param>
    /// <param name="timestamp">The timestamp indicating when the transition occurred.</param>
    public Result Close(PpmActor actor, LocalDate endDate, Instant timestamp)
    {
        if (!CanManagePortfolio(actor))
        {
            return Result.Failure(UnauthorizedManageActorError);
        }

        Guard.Against.Null(endDate, nameof(endDate));

        if (Status is not (ProjectPortfolioStatus.Active or ProjectPortfolioStatus.OnHold))
        {
            return Result.Failure("Only active or on hold portfolios can be closed.");
        }

        if (DateRange == null)
        {
            return Result.Failure("The portfolio must have a start date before it can be closed.");
        }

        if (endDate < DateRange.Start)
        {
            return Result.Failure("The end date cannot be earlier than the start date.");
        }

        if (_programs.Any(p => !p.IsClosed))
        {
            return Result.Failure("All programs must be completed or canceled before the portfolio can be closed.");
        }

        if (_projects.Any(p => !p.IsClosed))
        {
            return Result.Failure("All projects must be completed or canceled before the portfolio can be closed.");
        }

        DateRange = new FlexibleDateRange(DateRange.Start, endDate);
        ChangeStatus(ProjectPortfolioStatus.Closed, actor, timestamp);

        return Result.Success();
    }

    /// <summary>
    /// Archives the portfolio on behalf of an actor who must be authorized to manage it.
    /// </summary>
    /// <param name="actor">The acting employee and their administrator standing.</param>
    /// <param name="timestamp">The timestamp indicating when the transition occurred.</param>
    public Result Archive(PpmActor actor, Instant timestamp)
    {
        if (!CanManagePortfolio(actor))
        {
            return Result.Failure(UnauthorizedManageActorError);
        }

        if (Status != ProjectPortfolioStatus.Closed)
        {
            return Result.Failure("Only closed portfolios can be archived.");
        }

        ChangeStatus(ProjectPortfolioStatus.Archived, actor, timestamp);

        return Result.Success();
    }

    /// <summary>
    /// Moves the portfolio to <paramref name="toStatus"/> and records the transition. Callers set
    /// <see cref="DateRange"/> before calling, so the event carries the dates the transition left behind.
    /// </summary>
    /// <remarks>
    /// A portfolio keeps no status history, so this event is the whole record of the move.
    /// </remarks>
    private void ChangeStatus(ProjectPortfolioStatus toStatus, PpmActor actor, Instant timestamp)
    {
        var fromStatus = Status;

        Status = toStatus;

        AddDomainEvent(new ProjectPortfolioStatusChangedEvent(
            Id,
            Key,
            fromStatus.ToString(),
            LifecycleCategories<ProjectPortfolioStatus>.Of(fromStatus),
            toStatus.ToString(),
            LifecycleCategories<ProjectPortfolioStatus>.Of(toStatus),
            DateRange,
            actor.ToEventActor(),
            timestamp));
    }

    #endregion Lifecycle

    /// <summary>
    /// Creates and adds a new program to the portfolio.
    /// </summary>
    /// <param name="name">The name of the program.</param>
    /// <param name="description">The description of the program.</param>
    /// <param name="dateRange">The date range of the program (optional).</param>
    /// <param name="roles">The roles associated with the program (optional).</param>
    /// <param name="strategicThemes">The strategic themes associated with the program (optional).</param>
    /// <param name="actor">Who is making the change, for the domain event this raises.</param>
    /// <param name="timestamp"></param>
    /// <returns>A result containing the created program or an error.</returns>
    public Result<Program> CreateProgram(string name, string description, LocalDateRange? dateRange, Dictionary<ProgramRole, HashSet<Guid>>? roles, HashSet<Guid>? strategicThemes, EventActor actor, Instant timestamp)
    {
        if (!IsActive)
        {
            return Result.Failure<Program>("Programs can only be created in active or on-hold portfolios.");
        }

        var program = Program.Create(name, description, dateRange, Id, roles, strategicThemes, actor, timestamp);
        _programs.Add(program);

        return Result.Success(program);
    }

    /// <summary>
    /// Creates and adds a new project to the portfolio, optionally associating it with a valid and accepting program.
    /// </summary>
    /// <param name="name">The name of the project.</param>
    /// <param name="description">The description of the project.</param>
    /// <param name="key">The unique code for the project (2-20 uppercase alphanumeric characters or hyphens).</param>
    /// <param name="expenditureCategory">The Id of the expenditure category associated with the project.</param>
    /// <param name="dateRange">The date range of the project.</param>
    /// <param name="programId">The Id of the program the project should be associated with (optional).</param>
    /// <param name="businessCase">The strategic justification for the project (optional).</param>
    /// <param name="expectedBenefits">The measurable outcomes expected from the project (optional).</param>
    /// <param name="roles">The roles associated with the project (optional).</param>
    /// <param name="strategicThemes">The strategic themes associated with the project (optional).</param>
    /// <param name="timestamp"></param>
    /// <param name="actor">The actor to attribute the project's initial status history row to.</param>
    /// <param name="currentMaxRank">
    /// The highest existing project rank in this portfolio (supplied by the handler via a cheap scalar
    /// query so the aggregate need not load every project). The new project is ranked at the bottom:
    /// <c>currentMaxRank + RankStep</c>, or <see cref="RankStart"/> when this is the first ranked
    /// project. Ranking on create keeps every project ranked, so the board never has null neighbours.
    /// </param>
    /// <returns>A result containing the created project or an error.</returns>
    public Result<Project> CreateProject(string name, string description, ProjectKey key, int expenditureCategory, LocalDateRange? dateRange, Guid? programId, string? businessCase, string? expectedBenefits, Dictionary<ProjectRole, HashSet<Guid>>? roles, HashSet<Guid>? strategicThemes, Instant timestamp, PpmActor actor, double? currentMaxRank = null)
    {
        if (!IsActive)
        {
            return Result.Failure<Project>("Projects can only be created in active or on-hold portfolios.");
        }

        // Validate the program Id if provided
        Program? program = null;
        if (programId.HasValue)
        {
            program = _programs.SingleOrDefault(p => p.Id == programId.Value);
            if (program is null)
            {
                return Result.Failure<Project>("The specified program does not belong to this portfolio.");
            }

            if (program.AcceptingProjects is false)
            {
                return Result.Failure<Project>("The specified program is not in a valid state to accept projects.");
            }
        }

        // Rank the project at the bottom of the portfolio's ranking so every project is always ranked
        // from creation. The handler supplies the current max rank to avoid loading all projects.
        var rank = currentMaxRank is null ? RankStart : currentMaxRank.Value + RankStep;

        // Create the project (ranked from construction)
        var project = Project.Create(name, description, key, expenditureCategory, dateRange, Id, rank, programId, businessCase, expectedBenefits, roles, strategicThemes, timestamp, actor);

        // Add the project to the portfolio's project list
        _projects.Add(project);

        // Associate the project with the program if provided
        if (program is not null)
        {
            var addToProgramResult = program.AddProject(project, actor.ToEventActor(), timestamp);
            if (addToProgramResult.IsFailure)
            {
                return Result.Failure<Project>(addToProgramResult.Error);
            }
        }

        return Result.Success(project);
    }

    /// <summary>
    /// Reassigns a project to a different program on behalf of an actor who must be authorized to manage
    /// that project. The rule is the project's, not the portfolio's — reassignment is a change to the
    /// project, so a program-level Owner/Manager qualifies just as they would for any other project edit.
    /// </summary>
    /// <param name="actor">The acting employee and their administrator standing.</param>
    /// <param name="projectId">The project to reassign.</param>
    /// <param name="programId">The new program, or null to remove the project from its program.</param>
    public Result ChangeProjectProgram(PpmActor actor, Guid projectId, Guid? programId, Instant timestamp)
    {
        var project = _projects.SingleOrDefault(p => p.Id == projectId);
        if (project is null)
        {
            return Result.Failure("The specified project does not belong to this portfolio.");
        }

        // The portfolio owns both collections, so the project's ancestry is assembled here rather than
        // passed in.
        var ancestry = new ProjectAncestryRoles(
            _roles,
            project.ProgramId.HasValue
                ? _programs.SingleOrDefault(p => p.Id == project.ProgramId.Value)?.Roles
                : null);

        if (!project.CanManageProject(actor, ancestry))
        {
            return Result.Failure(
                "You are not authorized to manage this project. Project, program, or portfolio Owners and Managers may.");
        }

        if (project.ProgramId == programId)
        {
            return Result.Failure(programId is null
                ? "The project is not currently assigned to a program."
                : "The project is already associated with the specified program.");
        }

        var program = programId.HasValue ? _programs.SingleOrDefault(p => p.Id == programId.Value) : null;
        if (program is null && programId.HasValue)
        {
            return Result.Failure("The specified program does not belong to this portfolio.");
        }

        // Refused before the project leaves its current program, so a refusal leaves it where it was.
        if (program is not null && !program.AcceptingProjects)
        {
            return Result.Failure("The program is not accepting new projects.");
        }

        var currentProgram = project.ProgramId.HasValue
            ? _programs.SingleOrDefault(p => p.Id == project.ProgramId.Value)
            : null;
        if (project.ProgramId.HasValue && currentProgram is null)
        {
            return Result.Failure("The project is associated with an invalid program.");
        }

        if (currentProgram is not null)
        {
            var removeProjectResult = currentProgram.RemoveProject(project, actor.ToEventActor(), timestamp);
            if (removeProjectResult.IsFailure)
            {
                return Result.Failure(removeProjectResult.Error);
            }
        }

        if (program is not null)
        {
            var addToProgramResult = program.AddProject(project, actor.ToEventActor(), timestamp);
            if (addToProgramResult.IsFailure)
            {
                return Result.Failure(addToProgramResult.Error);
            }
        }
        else
        {
            var removeFromProgramResult = project.UpdateProgram(null, actor.ToEventActor(), timestamp);
            if (removeFromProgramResult.IsFailure)
            {
                return Result.Failure(removeFromProgramResult.Error);
            }
        }

        return Result.Success();
    }

    /// <summary>
    /// Deletes the specified program from the portfolio on behalf of an actor who must be authorized to manage
    /// the program. Needs this portfolio's <see cref="Roles"/> and the program's roles loaded: unloaded, they read
    /// as no leadership and refuse an authorized actor.
    /// </summary>
    /// <param name="programId">The program to delete.</param>
    /// <param name="actor">The acting employee and their administrator standing.</param>
    /// <param name="timestamp">When the program was deleted.</param>
    public Result DeleteProgram(Guid programId, PpmActor actor, Instant timestamp)
    {
        var program = _programs.SingleOrDefault(p => p.Id == programId);
        if (program is null)
        {
            return Result.Failure("The specified program does not belong to this portfolio.");
        }

        if (!program.CanManageProgram(actor, new ProgramAncestryRoles(_roles)))
        {
            return Result.Failure("You are not authorized to delete this program. Program or portfolio Owners and Managers may.");
        }

        if (IsReadOnly)
        {
            return Result.Failure(ReadOnlyErrorMessage);
        }

        if (program.Projects.Count != 0)
        {
            return Result.Failure("The program cannot be deleted while it has associated projects.");
        }

        if (!program.CanBeDeleted())
        {
            return Result.Failure("The program cannot be deleted.");
        }

        _programs.Remove(program);

        AddDomainEvent(new ProgramDeletedEvent(programId, actor.ToEventActor(), timestamp));

        return Result.Success();
    }

    /// <summary>
    /// Deletes the specified project from the portfolio on behalf of an actor who must be authorized to manage
    /// the project. Needs this portfolio's <see cref="Roles"/>, the project's roles and, when it is in a program,
    /// that program's roles loaded: unloaded, they read as no leadership and refuse an authorized actor.
    /// </summary>
    /// <param name="projectId">The project to delete.</param>
    /// <param name="actor">The acting employee and their administrator standing.</param>
    /// <param name="timestamp">When the project was deleted.</param>
    public Result DeleteProject(Guid projectId, PpmActor actor, Instant timestamp)
    {
        var project = _projects.SingleOrDefault(p => p.Id == projectId);
        if (project is null)
        {
            return Result.Failure("The specified project does not belong to this portfolio.");
        }

        Program? program = null;
        if (project.ProgramId.HasValue)
        {
            program = _programs.SingleOrDefault(p => p.Id == project.ProgramId.Value);
            if (program is null)
            {
                return Result.Failure("The project is associated with an invalid program.");
            }
        }

        if (!project.CanManageProject(actor, new ProjectAncestryRoles(_roles, program?.Roles)))
        {
            return Result.Failure("You are not authorized to delete this project. Project, program, or portfolio Owners and Managers may.");
        }

        if (IsReadOnly)
        {
            return Result.Failure(ReadOnlyErrorMessage);
        }

        if (!project.CanBeDeleted())
        {
            return Result.Failure("The project cannot be deleted.");
        }

        if (program is not null)
        {
            var removeProjectResult = program.DetachProjectForDeletion(project);
            if (removeProjectResult.IsFailure)
            {
                return Result.Failure(removeProjectResult.Error);
            }
        }

        _projects.Remove(project);

        AddDomainEvent(new ProjectDeletedEvent(projectId, actor.ToEventActor(), timestamp));

        return Result.Success();
    }

    /// <summary>
    /// Creates and adds a new strategic initiative to the portfolio.
    /// </summary>
    /// <param name="name">The name of the strategic initiative.</param>
    /// <param name="description">The description of the strategic initiative.</param>
    /// <param name="dateRange">The date range of the strategic initiative.</param>
    /// <param name="roles">The roles associated with the strategic initiative (optional).</param>
    /// <param name="actor">Who is making the change, for the domain event this raises.</param>
    /// <param name="timestamp">The timestamp indicating when the initiative was created.</param>
    /// <returns>A result containing the created strategic initiative or an error.</returns>
    public Result<StrategicInitiative> CreateStrategicInitiative(string name, string description, LocalDateRange dateRange, Dictionary<StrategicInitiativeRole, HashSet<Guid>>? roles, EventActor actor, Instant timestamp)
    {
        if (!IsActive)
        {
            return Result.Failure<StrategicInitiative>("Strategic initiatives can only be created in active or on-hold portfolios.");
        }

        var initiative = StrategicInitiative.Create(name, description, dateRange, Id, roles, actor, timestamp);
        _strategicInitiatives.Add(initiative);

        return Result.Success(initiative);
    }

    /// <summary>
    /// Deletes the specified strategic initiative from the portfolio.
    /// </summary>
    /// <param name="strategicInitiativeId"></param>
    /// <param name="actor">Who is making the change, for the domain event this raises.</param>
    /// <param name="timestamp">The timestamp indicating when the initiative was deleted.</param>
    /// <returns></returns>
    public Result DeleteStrategicInitiative(Guid strategicInitiativeId, EventActor actor, Instant timestamp)
    {
        var strategicInitiative = _strategicInitiatives.SingleOrDefault(p => p.Id == strategicInitiativeId);
        if (strategicInitiative is null)
        {
            return Result.Failure("The specified strategic initiative does not belong to this portfolio.");
        }

        if (IsReadOnly)
        {
            return Result.Failure(ReadOnlyErrorMessage);
        }

        if (!strategicInitiative.CanBeDeleted())
        {
            return Result.Failure("The strategic initiative cannot be deleted.");
        }

        strategicInitiative.RemoveAllProjects();
        _strategicInitiatives.Remove(strategicInitiative);

        AddDomainEvent(new StrategicInitiativeDeletedEvent(
            Id, strategicInitiative.Id, strategicInitiative.Key, strategicInitiative.Name, actor, timestamp));

        return Result.Success();
    }

    /// <summary>
    /// Checks if the portfolio is active on the specified date.
    /// </summary>
    public bool IsActiveOn(LocalDate date)
    {
        Guard.Against.Null(date, nameof(date));

        return DateRange is not null && DateRange.IsActiveOn(date);
    }

    /// <summary>
    /// Creates a new portfolio in the proposed status.
    /// </summary>
    /// <remarks>
    /// The creation event is raised after persistence because <see cref="Key"/> is assigned by the
    /// database — raised at construction it would carry zero.
    /// </remarks>
    /// <param name="actor">Who is making the change, for the domain event this raises.</param>
    /// <param name="timestamp">The timestamp indicating when the portfolio was created.</param>
    public static ProjectPortfolio Create(string name, string description, Dictionary<ProjectPortfolioRole, HashSet<Guid>>? roles, EventActor actor, Instant timestamp)
    {
        var portfolio = new ProjectPortfolio(name, description, ProjectPortfolioStatus.Proposed, roles);

        // Captured now, not when the action runs: the event records the portfolio as created, and an
        // import activates or pauses it before the first save. Only Key waits for the save that assigns it.
        var createdName = portfolio.Name;
        var createdDescription = portfolio.Description;
        var createdStatus = (int)portfolio.Status;
        var createdRoles = portfolio.RoleMap();

        portfolio.AddPostPersistenceAction(() => portfolio.AddDomainEvent(new ProjectPortfolioCreatedEvent(
            portfolio.Id,
            portfolio.Key,
            createdName,
            createdDescription,
            createdStatus,
            createdRoles,
            actor,
            timestamp)));

        return portfolio;
    }
}
