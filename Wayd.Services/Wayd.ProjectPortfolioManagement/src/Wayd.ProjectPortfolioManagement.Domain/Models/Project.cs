using Ardalis.GuardClauses;
using System.Linq.Expressions;
using CSharpFunctionalExtensions;
using Wayd.Common.Domain.Enums;
using Wayd.Common.Domain.Enums.ProjectPortfolioManagement;
using Wayd.Common.Domain.Events.ProjectPortfolioManagement;
using Wayd.Common.Domain.StatusWorkflows;
using Wayd.Common.Domain.StatusWorkflows.Enums;
using Wayd.Common.Domain.Interfaces.ProjectPortfolioManagement;
using Wayd.Common.Domain.Models.HealthChecks;
using Wayd.Common.Domain.Models.ProjectPortfolioManagement;
using Wayd.Common.Domain.Scoring;
using Wayd.ProjectPortfolioManagement.Domain.Enums;
using Wayd.ProjectPortfolioManagement.Domain.Models.Authorization;
using Wayd.ProjectPortfolioManagement.Domain.Models.Scoring;
using Wayd.ProjectPortfolioManagement.Domain.Models.StrategicInitiatives;
using NodaTime;
using Wayd.Common.Domain.Events;

namespace Wayd.ProjectPortfolioManagement.Domain.Models;

/// <summary>
/// Represents an individual project within a portfolio or program.
/// </summary>
public sealed class Project : BaseAuditableEntity, IHasIdAndKey<ProjectKey>, ISimpleProjectWithLifecycle
{
    private const string UnauthorizedManageActorError =
        "You are not authorized to manage this project. Project, program, or portfolio Owners and Managers may.";

    private const string UnauthorizedTaskStatusError =
        "You are not authorized to change this task's status or progress. Project, program, or portfolio Owners and Managers, and the task's assignees, may.";

    private readonly HashSet<RoleAssignment<ProjectRole>> _roles = [];
    private readonly HashSet<StrategicThemeTag<Project>> _strategicThemeTags = [];
    private readonly HashSet<StrategicInitiativeProject> _strategicInitiativeProjects = [];
    private readonly List<ProjectStage> _stages = [];
    private readonly List<ProjectTask> _tasks = [];
    private readonly List<ProjectHealthCheck> _healthChecks = [];
    private readonly List<ProjectScore> _scores = [];
    private readonly List<ProjectStatusHistory> _statusHistory = [];
    private readonly List<ProjectDeliverable> _deliverables = [];

    private Project() { }

    private Project(string name, string description, ProjectKey key, ProjectStatus status, int expenditureCategoryId, LocalDateRange? dateRange, Guid portfolioId, double rank, Guid? programId = null, string? businessCase = null, string? expectedBenefits = null, Dictionary<ProjectRole, HashSet<Guid>>? roles = null, HashSet<Guid>? strategicThemes = null)
    {
        if (Status is ProjectStatus.Active or ProjectStatus.Completed && dateRange is null)
        {
            throw new InvalidOperationException("An active and completed project must have a start and end date.");
        }

        Name = name;
        Description = description;
        Key = key;
        Status = status;
        ExpenditureCategoryId = expenditureCategoryId;
        DateRange = dateRange;
        BusinessCase = businessCase?.Trim();
        ExpectedBenefits = expectedBenefits?.Trim();
        Rank = rank;

        PortfolioId = portfolioId;
        ProgramId = programId;

        _roles = roles?
            .SelectMany(r => r.Value
                .Select(e => new RoleAssignment<ProjectRole>(Id, r.Key, e)))
            .ToHashSet()
            ?? [];

        _strategicThemeTags = strategicThemes?.Select(t => new StrategicThemeTag<Project>(Id, t)).ToHashSet()
            ?? [];
    }

    /// <summary>
    /// The unique key of the project used for task key generation (e.g., "APOLLO", "MARS").
    /// This is an alternate key to the Id.
    /// Must be 2-20 uppercase alphanumeric characters or hyphens.
    /// </summary>
    public ProjectKey Key { get; private set; } = default!;

    /// <summary>
    /// The name of the project.
    /// </summary>
    public string Name
    {
        get;
        private set => field = Guard.Against.NullOrWhiteSpace(value, nameof(Name)).Trim();
    } = default!;

    /// <summary>
    /// A concise summary of what the project delivers and its scope.
    /// Serves as the elevator pitch — what is being built or delivered.
    /// </summary>
    public string Description
    {
        get;
        private set => field = Guard.Against.NullOrWhiteSpace(value, nameof(Description)).Trim();
    } = default!;

    /// <summary>
    /// The strategic justification for the project — why it should be funded.
    /// Captures the problem being solved or opportunity being pursued, the strategic rationale,
    /// and key assumptions underpinning the investment decision.
    /// </summary>
    public string? BusinessCase { get; private set; }

    /// <summary>
    /// The specific, measurable outcomes expected upon successful delivery of the project.
    /// Examples include revenue growth, cost savings, compliance achievement, or efficiency improvements.
    /// Used to evaluate project success during and after completion.
    /// </summary>
    public string? ExpectedBenefits { get; private set; }

    /// <summary>
    /// The current status of the project.
    /// </summary>
    public ProjectStatus Status { get; private set; }

    /// <summary>
    /// Indicates if the project is in a closed state.
    /// </summary>
    public bool IsClosed => Status is ProjectStatus.Completed or ProjectStatus.Canceled;

    /// <summary>Where <see cref="Status"/> stands in the project's lifecycle.</summary>
    public LifecycleCategory LifecycleCategory => ProjectStatusLifecycle.CategoryOf(Status);

    /// <summary>
    /// The roles associated with the project.
    /// </summary>
    public IReadOnlyCollection<RoleAssignment<ProjectRole>> Roles => _roles;

    /// <summary>
    /// The date range defining the project's planned timeline.
    /// </summary>
    public LocalDateRange? DateRange { get; private set; }

    /// <summary>
    /// The Id of the expenditure category associated with the project.
    /// </summary>
    public int ExpenditureCategoryId { get; private set; }

    /// <summary>
    /// The expenditure category associated with the project.
    /// </summary>
    public ExpenditureCategory? ExpenditureCategory { get; private set; }

    /// <summary>
    /// The Id of the portfolio to which this project belongs.
    /// </summary>
    public Guid PortfolioId { get; private set; }

    /// <summary>
    /// The portfolio associated with this project.
    /// </summary>
    public ProjectPortfolio? Portfolio { get; private set; }

    /// <summary>
    /// The Id of the program to which this project belongs (optional).
    /// </summary>
    public Guid? ProgramId { get; private set; }

    /// <summary>
    /// The program associated with this project (if any).
    /// </summary>
    public Program? Program { get; private set; }

    /// <summary>
    /// The Id of the project lifecycle assigned to this project.
    /// Required before a project can be approved.
    /// </summary>
    public Guid? ProjectLifecycleId { get; private set; }

    /// <summary>
    /// The project lifecycle assigned to this project.
    /// </summary>
    public ProjectLifecycle? ProjectLifecycle { get; private set; }

    /// <summary>
    /// The project's fractional sort key within its portfolio's ranking (Jira-style: an opaque
    /// between-able key, not the displayed position; the #1/#2/#3 shown to users is derived at read
    /// time). Every project is ranked from creation, so this is always set. A human prioritization,
    /// independent of the computed score. Mutated only via the owning <see cref="ProjectPortfolio"/>
    /// aggregate.
    /// </summary>
    public double Rank { get; private set; }

    /// <summary>
    /// The strategic theme tags associated with this project.
    /// </summary>
    public IReadOnlyCollection<StrategicThemeTag<Project>> StrategicThemeTags => _strategicThemeTags;

    /// <summary>
    /// The strategic initiatives associated with this project.
    /// </summary>
    public IReadOnlyCollection<StrategicInitiativeProject> StrategicInitiativeProjects => _strategicInitiativeProjects;

    /// <summary>
    /// The stages associated with this project, created from the assigned lifecycle.
    /// </summary>
    public IReadOnlyCollection<ProjectStage> Stages => _stages.AsReadOnly();

    /// <summary>
    /// The tasks associated with this project.
    /// </summary>
    public IReadOnlyCollection<ProjectTask> Tasks => _tasks.AsReadOnly();

    /// <summary>
    /// Full history of health checks for this project, ordered by EF as loaded.
    /// Domain invariant: at most one check is non-expired at any instant.
    /// </summary>
    public IReadOnlyCollection<ProjectHealthCheck> HealthChecks => _healthChecks.AsReadOnly();

    /// <summary>
    /// Full history of recorded scores for this project. Each is an immutable snapshot; the current
    /// score is the one with the highest <see cref="ProjectScore.Sequence"/>.
    /// </summary>
    public IReadOnlyCollection<ProjectScore> Scores => _scores.AsReadOnly();

    /// <summary>
    /// A denormalised summary of the project's most recent score (value, date, scorer, model),
    /// maintained for cheap list/grid reads without joining to the score history. Null until the
    /// project has been scored. Always reflects <see cref="LatestScore"/>.
    /// </summary>
    public ScoreSummary? CurrentScore { get; private set; }

    /// <summary>
    /// The project's most recent score snapshot from the loaded history, or null if it has never been
    /// scored. Requires the <see cref="Scores"/> collection to be loaded; for list views prefer the
    /// denormalised <see cref="CurrentScore"/> summary.
    /// </summary>
    public ProjectScore? LatestScore => _scores.OrderByDescending(s => s.Sequence).FirstOrDefault();

    /// <summary>
    /// The full history of status transitions for this project, in the order EF loaded them. The head
    /// of this history and <see cref="Status"/> always agree — every transition after the origin row
    /// written at creation goes through <see cref="ChangeStatus"/>, which writes both.
    /// </summary>
    public IReadOnlyCollection<ProjectStatusHistory> StatusHistory => _statusHistory.AsReadOnly();

    /// <summary>
    /// How many status transitions this project has recorded, and therefore the sequence number the next
    /// one takes.
    /// </summary>
    /// <remarks>
    /// Denormalised so that appending a transition does not require the history to be loaded. Do not derive
    /// the next sequence from the collection: every transition handler would have to <c>.Include</c> the
    /// whole history, and one that forgot would restart the numbering and collide with the rows already
    /// stored — a mistake the compiler cannot catch.
    ///
    /// Set only where a row is appended — <see cref="ChangeStatus"/> and the origin row written at
    /// creation — so the count and the history cannot drift apart.
    /// </remarks>
    public int StatusTransitionCount { get; private set; }

    /// <summary>
    /// The things the project has committed to produce, each accepted against its own criteria.
    /// </summary>
    /// <remarks>
    /// A method that reads the whole set — <see cref="Complete"/>, adding and reordering deliverables — needs it
    /// loaded. An unloaded collection reads as a project with no deliverables, so a missing <c>.Include</c> would
    /// let a project complete with deliverables still open.
    /// </remarks>
    public IReadOnlyCollection<ProjectDeliverable> Deliverables => _deliverables.AsReadOnly();

    /// <summary>
    /// How many changes the project record and its deliverables have been through: the concurrency token that
    /// stops two saves read at the same revision from both passing their checks.
    /// </summary>
    /// <remarks>
    /// Advanced by every change that raises an event, which is every change to the record and its deliverables.
    /// Plan changes (stages and tasks) raise no events yet and do not advance it, so editing the plan never
    /// conflicts with editing the project. A rule spanning the deliverables — no open deliverable on a
    /// completed project — holds because both sides of a race write this row.
    /// </remarks>
    public int Revision { get; private set; }

    /// <summary>Whether the project is still at the revision a change was prepared against.</summary>
    public bool IsAtRevision(int revision) => Revision == revision;

    /// <summary>
    /// Indicates whether the project can be deleted — only while it has never left its initial status.
    /// </summary>
    /// <remarks>
    /// Being Proposed is not sufficient, because a project can be reverted back to Proposed after having
    /// run. Deleting takes the status history with it, so a project that advanced and was then reverted
    /// stays undeletable: the record of what happened to it outlives the decision to reverse it.
    ///
    /// Requires <see cref="StatusHistory"/> to be loaded — an unloaded history reads as a project that
    /// never advanced, and this returns true when it should not.
    /// </remarks>
    public bool CanBeDeleted() => s_isDeletable(this);

    /// <summary>
    /// The rule behind <see cref="CanBeDeleted"/> as an expression, so a read projection can evaluate it in
    /// SQL and offer Delete only when the aggregate will accept it.
    /// </summary>
    public static readonly Expression<Func<Project, bool>> IsDeletable = p =>
        p.Status == ProjectStatus.Proposed
        && !p.StatusHistory.Any(h => h.FromStatus == ProjectStatus.Proposed);

    private static readonly Func<Project, bool> s_isDeletable = IsDeletable.Compile();

    /// <summary>
    /// Whether the project belongs to a closed program (Completed or Canceled) or a closed or archived
    /// portfolio. <see cref="RevertStatus"/> refuses such a project; this expression lets a read projection
    /// evaluate the same condition in SQL. Keep the two in agreement.
    /// </summary>
    public static readonly Expression<Func<Project, bool>> HasClosedParent = p =>
        (p.Program != null
            && (p.Program.Status == ProgramStatus.Completed || p.Program.Status == ProgramStatus.Canceled))
        || (p.Portfolio != null
            && (p.Portfolio.Status == ProjectPortfolioStatus.Closed || p.Portfolio.Status == ProjectPortfolioStatus.Archived));

    /// <summary>
    /// Updates the core details of the project on behalf of an actor who must be authorized to manage it.
    /// </summary>
    /// <param name="actor">The acting employee and their administrator standing.</param>
    /// <param name="ancestry">Role assignments on the parent portfolio and program.</param>
    /// <param name="name">The new name to assign to the project. Cannot be null.</param>
    /// <param name="description">The new description to assign to the project. Cannot be null.</param>
    /// <param name="businessCase">The new business case.</param>
    /// <param name="expectedBenefits">The new expected benefits.</param>
    /// <param name="expenditureCategoryId">The new expenditure category ID to assign to the project.</param>
    /// <param name="timestamp">The timestamp indicating when the update occurred.</param>
    public Result UpdateDetails(
        PpmActor actor,
        ProjectAncestryRoles ancestry,
        string name,
        string description,
        string? businessCase,
        string? expectedBenefits,
        int expenditureCategoryId,
        Instant timestamp)
    {
        if (!CanManageProject(actor, ancestry))
        {
            return Result.Failure(UnauthorizedManageActorError);
        }

        // Compared after assignment, never against the arguments: the setters normalise, so a caller
        // passing "Atlas " where "Atlas" is stored has changed nothing.
        var before = CurrentDetails();

        Name = name;
        Description = description;
        BusinessCase = businessCase?.Trim();
        ExpectedBenefits = expectedBenefits?.Trim();
        ExpenditureCategoryId = expenditureCategoryId;

        if (before != CurrentDetails())
        {
            Raise(new ProjectDetailsUpdatedEvent(this, ExpenditureCategoryId, BusinessCase, ExpectedBenefits, before, actor.ToEventActor(), timestamp));
        }

        return Result.Success();
    }

    private ProjectDetails CurrentDetails() =>
        new(Name, Description, ExpenditureCategoryId, BusinessCase, ExpectedBenefits);

    /// <summary>
    /// Replaces the project's role assignments on behalf of an actor who must be authorized to manage it.
    /// The only way to change them: the API, the importers and the agent tools all replace the whole set,
    /// and a single entry point means one authorization check and one event describing the net result.
    /// Role assignment is gated because it is the path by which membership itself is granted — leaving it
    /// open would let any holder of the Update permission make themselves an Owner.
    /// </summary>
    /// <param name="actor">The acting employee and their administrator standing.</param>
    /// <param name="ancestry">Role assignments on the parent portfolio and program.</param>
    /// <param name="updatedRoles">The replacement role assignments.</param>
    public Result UpdateRoles(PpmActor actor, ProjectAncestryRoles ancestry, Dictionary<ProjectRole, HashSet<Guid>> updatedRoles, Instant timestamp)
    {
        if (!CanManageProject(actor, ancestry))
        {
            return Result.Failure(UnauthorizedManageActorError);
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
            Raise(new ProjectRolesChangedEventV2(Id, Key, added, removed, after, actor.ToEventActor(), timestamp));
        }

        return result;
    }

    /// <summary>
    /// Updates the project's timeline on behalf of an actor who must be authorized to manage it. Dates
    /// are gated because lifecycle guards read them — moving them changes which transitions are legal.
    /// </summary>
    /// <param name="actor">The acting employee and their administrator standing.</param>
    /// <param name="ancestry">Role assignments on the parent portfolio and program.</param>
    /// <param name="dateRange">The new timeline, or null to clear it.</param>
    /// <param name="timestamp">The timestamp indicating when the change occurred.</param>
    public Result UpdateTimeline(PpmActor actor, ProjectAncestryRoles ancestry, LocalDateRange? dateRange, Instant timestamp)
    {
        if (!CanManageProject(actor, ancestry))
        {
            return Result.Failure(UnauthorizedManageActorError);
        }

        if (Status is ProjectStatus.Active or ProjectStatus.Completed && dateRange is null)
        {
            return Result.Failure("Active and completed projects must have a start and end date.");
        }

        if (Equals(DateRange, dateRange))
        {
            return Result.Success();
        }

        var previousDateRange = DateRange;
        DateRange = dateRange;

        Raise(new ProjectTimelineChangedEventV2(Id, Key, previousDateRange, DateRange, actor.ToEventActor(), timestamp));

        return Result.Success();
    }

    /// <summary>
    /// Updates the project's key on behalf of an actor who must be authorized to manage it, cascading the
    /// change to all linked tasks.
    /// </summary>
    /// <param name="actor">The acting employee and their administrator standing.</param>
    /// <param name="ancestry">Role assignments on the parent portfolio and program.</param>
    /// <param name="key">The new project key.</param>
    /// <param name="timestamp">The timestamp indicating when the change occurred.</param>
    public Result ChangeKey(PpmActor actor, ProjectAncestryRoles ancestry, ProjectKey key, Instant timestamp)
    {
        if (!CanManageProject(actor, ancestry))
        {
            return Result.Failure(UnauthorizedManageActorError);
        }

        Guard.Against.Null(key, nameof(key));

        if (Key.Value == key.Value)
        {
            return Result.Success();
        }

        var previousKey = Key;
        Key = key;

        Raise(new ProjectKeyChangedEventV2(Id, previousKey, Key, actor.ToEventActor(), timestamp));

        foreach (var task in _tasks)
        {
            var updateResult = task.UpdateProjectKey(Key);
            if (updateResult.IsFailure)
            {
                return updateResult;
            }
        }

        return Result.Success();
    }

    private Dictionary<int, Guid[]> RoleMap() => RoleManager.ToRoleMap(_roles);

    /// <summary>
    /// Repositions this project within its portfolio's ranking. Internal so only the owning
    /// <see cref="ProjectPortfolio"/> aggregate sets it (callers go through MoveProjectRanks /
    /// RebalanceRanks).
    /// </summary>
    internal void SetRank(double rank) => Rank = rank;

    /// <summary>
    /// Updates the project's program association.
    /// </summary>
    /// <param name="program"></param>
    internal Result UpdateProgram(Program? program, EventActor actor, Instant timestamp)
    {
        if (program is null)
        {
            if (ProgramId is { } previousProgramId)
            {
                ProgramId = null;
                Raise(new ProjectReparentedEventV2(Id, Key, PortfolioId, previousProgramId, null, actor, timestamp));
            }

            return Result.Success();
        }

        if (program.PortfolioId != PortfolioId)
        {
            return Result.Failure("The project must belong to the same portfolio as the program.");
        }

        if (ProgramId == program.Id)
        {
            return Result.Success();
        }

        var previous = ProgramId;
        ProgramId = program.Id;

        Raise(new ProjectReparentedEventV2(Id, Key, PortfolioId, previous, ProgramId, actor, timestamp));

        return Result.Success();
    }

    /// <summary>
    /// Drops the program association without announcing a reparenting, for a project that is being
    /// deleted. The project is about to stop existing, so "moved out of its program" is not a fact
    /// anyone needs; <c>ProjectDeletedEvent</c> is the whole story.
    /// </summary>
    internal void ClearProgramForDeletion() => ProgramId = null;

    /// <summary>
    /// Updates the strategic themes associated with this project.
    /// </summary>
    /// <param name="strategicThemeIds"></param>
    public Result UpdateStrategicThemes(PpmActor actor, ProjectAncestryRoles ancestry, HashSet<Guid> strategicThemeIds, Instant timestamp)
    {
        if (!CanManageProject(actor, ancestry))
        {
            return Result.Failure(UnauthorizedManageActorError);
        }

        Guard.Against.Null(strategicThemeIds, nameof(strategicThemeIds));

        var before = ThemeIds();

        var result = StrategicThemeTagManager<Project>.UpdateTags(_strategicThemeTags, Id, strategicThemeIds, "project");
        if (result.IsSuccess)
        {
            RaiseIfThemesChanged(before, actor, timestamp);
        }

        return result;
    }

    private HashSet<Guid> ThemeIds() => [.. _strategicThemeTags.Select(x => x.StrategicThemeId)];

    // The update command replaces the tag set on every save, so most calls change nothing; raising
    // regardless would report a change on edits that never touched the themes. Sorted so the same
    // change always produces the same payload.
    private void RaiseIfThemesChanged(HashSet<Guid> before, PpmActor actor, Instant timestamp)
    {
        var after = ThemeIds();
        Guid[] added = [.. after.Except(before).Order()];
        Guid[] removed = [.. before.Except(after).Order()];
        if (added.Length == 0 && removed.Length == 0)
        {
            return;
        }

        Raise(new ProjectStrategicThemesChangedEventV2(
            Id, Key, added, removed, [.. after.Order()], actor.ToEventActor(), timestamp));
    }

    #region Lifecycle

    /// <summary>
    /// Assigns a project lifecycle on behalf of an actor who must be authorized to manage the project.
    /// </summary>
    /// <param name="actor">The acting employee and their administrator standing.</param>
    /// <param name="ancestry">Role assignments on the parent portfolio and program.</param>
    /// <param name="lifecycle">The lifecycle to assign. Must be in Active state.</param>
    public Result AssignLifecycle(PpmActor actor, ProjectAncestryRoles ancestry, ProjectLifecycle lifecycle, Instant timestamp)
    {
        if (!CanManageProject(actor, ancestry))
        {
            return Result.Failure(UnauthorizedManageActorError);
        }

        Guard.Against.Null(lifecycle, nameof(lifecycle));

        if (IsClosed)
        {
            return Result.Failure("Cannot assign a lifecycle to a closed project.");
        }

        if (lifecycle.State != ProjectLifecycleState.Active)
        {
            return Result.Failure("Only active lifecycles can be assigned to projects.");
        }

        if (ProjectLifecycleId.HasValue)
        {
            return Result.Failure("A lifecycle is already assigned to this project. Use ChangeLifecycle to switch lifecycles.");
        }

        ProjectLifecycleId = lifecycle.Id;
        ProjectLifecycle = lifecycle;

        foreach (var lifecycleStage in lifecycle.Stages.OrderBy(p => p.Order))
        {
            _stages.Add(ProjectStage.Create(Id, lifecycleStage));
        }

        Raise(new ProjectLifecycleAssignedEventV2(
            Id, Key, lifecycle.Id, lifecycle.Name, _stages.Count, actor.ToEventActor(), timestamp));

        return Result.Success();
    }

    /// <summary>
    /// Changes the project's lifecycle on behalf of an actor who must be authorized to manage it.
    /// </summary>
    /// <param name="actor">The acting employee and their administrator standing.</param>
    /// <param name="ancestry">Role assignments on the parent portfolio and program.</param>
    /// <param name="newLifecycle">The new lifecycle to assign.</param>
    /// <param name="stageMapping">Maps old project stage IDs to new lifecycle stage IDs.</param>
    public Result ChangeLifecycle(
        PpmActor actor,
        ProjectAncestryRoles ancestry,
        ProjectLifecycle newLifecycle,
        Dictionary<Guid, Guid> stageMapping,
        Instant timestamp)
    {
        if (!CanManageProject(actor, ancestry))
        {
            return Result.Failure(UnauthorizedManageActorError);
        }

        Guard.Against.Null(newLifecycle, nameof(newLifecycle));
        Guard.Against.Null(stageMapping, nameof(stageMapping));

        if (IsClosed)
        {
            return Result.Failure("Cannot change the lifecycle of a closed project.");
        }

        if (!ProjectLifecycleId.HasValue)
        {
            return Result.Failure("No lifecycle is currently assigned. Use AssignLifecycle instead.");
        }

        if (newLifecycle.State != ProjectLifecycleState.Active)
        {
            return Result.Failure("Only active lifecycles can be assigned to projects.");
        }

        if (newLifecycle.Id == ProjectLifecycleId.Value)
        {
            return Result.Failure("The new lifecycle must be different from the current lifecycle.");
        }

        // Read before anything moves, so a project loaded without its lifecycle fails with nothing changed.
        var previous = CurrentLifecycle();

        var stagesWithTasks = _stages
            .Where(p => _tasks.Any(t => t.ProjectStageId == p.Id))
            .ToList();

        foreach (var stage in stagesWithTasks)
        {
            if (!stageMapping.ContainsKey(stage.Id))
            {
                return Result.Failure($"Stage '{stage.Name}' has tasks but is not included in the stage mapping.");
            }
        }

        var newLifecycleStageIds = newLifecycle.Stages.Select(p => p.Id).ToHashSet();
        foreach (var (oldStageId, newLifecycleStageId) in stageMapping)
        {
            if (!newLifecycleStageIds.Contains(newLifecycleStageId))
            {
                return Result.Failure($"Target lifecycle stage '{newLifecycleStageId}' does not exist in the new lifecycle.");
            }
        }

        var newStages = new List<ProjectStage>();
        foreach (var lifecycleStage in newLifecycle.Stages.OrderBy(p => p.Order))
        {
            newStages.Add(ProjectStage.Create(Id, lifecycleStage));
        }

        // stageMapping goes old project stage → new lifecycle stage; this goes old project stage → new project stage.
        var oldToNewStageMap = new Dictionary<Guid, Guid>();
        foreach (var (oldStageId, newLifecycleStageId) in stageMapping)
        {
            var newStage = newStages.FirstOrDefault(p => p.ProjectLifecycleStageId == newLifecycleStageId);
            if (newStage is null)
            {
                return Result.Failure($"Could not find new stage for lifecycle stage '{newLifecycleStageId}'.");
            }
            oldToNewStageMap[oldStageId] = newStage.Id;
        }

        var remappedTaskCount = 0;
        foreach (var task in _tasks)
        {
            if (oldToNewStageMap.TryGetValue(task.ProjectStageId, out var newStageId))
            {
                task.ChangeStage(newStageId);
            }
            else
            {
                // Unreachable after the mapping check above; keeps a task off a stage that is about to be removed.
                task.ChangeStage(newStages.First().Id);
            }

            remappedTaskCount++;
        }

        _stages.Clear();
        foreach (var newStage in newStages)
        {
            _stages.Add(newStage);
        }

        ProjectLifecycleId = newLifecycle.Id;
        ProjectLifecycle = newLifecycle;

        Raise(new ProjectLifecycleChangedEventV2(
            Id, Key, previous.Id, previous.Name, newLifecycle.Id, newLifecycle.Name, _stages.Count, remappedTaskCount,
            actor.ToEventActor(), timestamp));

        return Result.Success();
    }

    /// <summary>
    /// The assigned lifecycle, which the lifecycle-changed event names as the one being replaced.
    /// </summary>
    /// <remarks>
    /// Throws rather than returning null when a lifecycle is assigned but was not loaded: the project has to
    /// be read with <c>.Include(p =&gt; p.ProjectLifecycle)</c> before its lifecycle changes, and without this
    /// a missing include would publish the replaced lifecycle with a silently null name.
    /// </remarks>
    private ProjectLifecycle CurrentLifecycle()
    {
        if (ProjectLifecycle is null || ProjectLifecycle.Id != ProjectLifecycleId)
        {
            throw new InvalidOperationException(
                $"Project {Id} has lifecycle {ProjectLifecycleId} assigned, but it was not loaded. " +
                "Include Project.ProjectLifecycle before changing it.");
        }

        return ProjectLifecycle;
    }

    /// <summary>
    /// Approves the project on behalf of an actor who must be authorized to manage it.
    /// </summary>
    /// <param name="actor">The acting employee and their administrator standing.</param>
    /// <param name="ancestry">Role assignments on the parent portfolio and program.</param>
    /// <param name="timestamp">The timestamp indicating when the transition occurred.</param>
    /// <param name="reason">An optional explanation for the transition.</param>
    public Result Approve(PpmActor actor, ProjectAncestryRoles ancestry, Instant timestamp, string? reason = null)
    {
        if (!CanManageProject(actor, ancestry))
        {
            return Result.Failure(UnauthorizedManageActorError);
        }

        if (Status != ProjectStatus.Proposed)
        {
            return Result.Failure("Only proposed projects can be approved.");
        }

        if (!ProjectLifecycleId.HasValue)
        {
            return Result.Failure("A project lifecycle must be assigned before the project can be approved.");
        }

        ChangeStatus(ProjectStatus.Approved, actor, timestamp, reason);

        return Result.Success();
    }

    /// <summary>
    /// Activates the project on behalf of an actor who must be authorized to manage it.
    /// </summary>
    /// <param name="actor">The acting employee and their administrator standing.</param>
    /// <param name="ancestry">Role assignments on the parent portfolio and program.</param>
    /// <param name="timestamp">The timestamp indicating when the transition occurred.</param>
    /// <param name="reason">An optional explanation for the transition.</param>
    public Result Activate(PpmActor actor, ProjectAncestryRoles ancestry, Instant timestamp, string? reason = null)
    {
        if (!CanManageProject(actor, ancestry))
        {
            return Result.Failure(UnauthorizedManageActorError);
        }

        if (Status is not (ProjectStatus.Proposed or ProjectStatus.Approved))
        {
            return Result.Failure("Only proposed or approved projects can be activated.");
        }

        if (DateRange is null)
        {
            return Result.Failure("The project must have a start and end date before it can be activated.");
        }

        ChangeStatus(ProjectStatus.Active, actor, timestamp, reason);

        return Result.Success();
    }

    /// <summary>
    /// Marks the project as completed on behalf of an actor who must be authorized to manage it. Refused while
    /// any deliverable is open; needs <see cref="Deliverables"/> loaded.
    /// </summary>
    /// <param name="actor">The acting employee and their administrator standing.</param>
    /// <param name="ancestry">Role assignments on the parent portfolio and program.</param>
    /// <param name="timestamp">The timestamp indicating when the transition occurred.</param>
    /// <param name="reason">An optional explanation for the transition.</param>
    public Result Complete(PpmActor actor, ProjectAncestryRoles ancestry, Instant timestamp, string? reason = null)
    {
        if (!CanManageProject(actor, ancestry))
        {
            return Result.Failure(UnauthorizedManageActorError);
        }

        if (Status != ProjectStatus.Active)
        {
            return Result.Failure("Only active projects can be completed.");
        }

        if (DateRange == null)
        {
            return Result.Failure("The project must have a start and end date before it can be completed.");
        }

        var open = _deliverables.Count(d => d.IsOpen);
        if (open > 0)
        {
            return Result.Failure(open == 1
                ? "A deliverable is still open. Accept or descope it before completing the project."
                : $"{open} deliverables are still open. Accept or descope them before completing the project.");
        }

        ChangeStatus(ProjectStatus.Completed, actor, timestamp, reason);

        return Result.Success();
    }

    /// <summary>
    /// Cancels the project on behalf of an actor who must be authorized to manage it, descoping every open
    /// deliverable — a canceled project delivers nothing more — with <see cref="CanceledDeliverableReason"/>,
    /// attributed to the actor. Needs <see cref="Deliverables"/> loaded.
    /// </summary>
    /// <remarks>
    /// Reverting the cancellation later leaves those deliverables descoped; reopening one is a deliberate move.
    /// </remarks>
    /// <param name="actor">The acting employee and their administrator standing.</param>
    /// <param name="ancestry">Role assignments on the parent portfolio and program.</param>
    /// <param name="timestamp">The timestamp indicating when the transition occurred.</param>
    /// <param name="reason">An optional explanation for the transition.</param>
    /// <param name="descopedStatus">
    /// The status meaning Descoped in the deliverable workflow, resolved by the caller. Needed only when a
    /// deliverable is open.
    /// </param>
    /// <exception cref="ArgumentException">A deliverable is open and <paramref name="descopedStatus"/> is not a Removed status.</exception>
    public Result Cancel(PpmActor actor, ProjectAncestryRoles ancestry, Instant timestamp, string? reason = null, StatusRef? descopedStatus = null)
    {
        if (!CanManageProject(actor, ancestry))
        {
            return Result.Failure(UnauthorizedManageActorError);
        }

        if (Status is ProjectStatus.Completed or ProjectStatus.Canceled)
        {
            return Result.Failure("The project is already completed or canceled.");
        }

        var open = _deliverables.Where(d => d.IsOpen).OrderBy(d => d.Order).ToList();
        if (open.Count > 0)
        {
            if (descopedStatus is null || descopedStatus.Category != StatusCategory.Removed)
                throw new ArgumentException(
                    "Canceling a project with open deliverables needs the deliverable workflow's Descoped status.", nameof(descopedStatus));

            // Checked for every deliverable before any moves, so a refusal leaves the project as it was.
            if (open.Any(d => d.StatusWorkflowId != descopedStatus.WorkflowId))
                return Result.Failure("A deliverable follows a different workflow than the one its project's deliverables follow. Reload and try again.");

            foreach (var deliverable in open)
            {
                var allowed = deliverable.CanMoveTo(descopedStatus, CanceledDeliverableReason);
                if (allowed.IsFailure)
                    return allowed;
            }

            foreach (var deliverable in open)
            {
                var moved = MoveDeliverable(deliverable, descopedStatus, CanceledDeliverableReason, actor, timestamp);
                if (moved.IsFailure)
                    return moved;
            }
        }

        ChangeStatus(ProjectStatus.Canceled, actor, timestamp, reason);

        return Result.Success();
    }

    /// <summary>The reason recorded on each deliverable that canceling its project descopes.</summary>
    public const string CanceledDeliverableReason = "The project was canceled.";

    /// <summary>
    /// Moves the project back to an earlier status on behalf of an actor who must be authorized to manage
    /// it. Fails unless <paramref name="toStatus"/> is one of <see cref="RevertableStatuses"/>, a
    /// <paramref name="reason"/> is supplied, and the parent program and portfolio are both open.
    /// </summary>
    /// <remarks>
    /// The reason is required here, not only in the command validator, so that no caller — importer, MCP
    /// tool, or future handler — can record a reversal without one.
    /// </remarks>
    /// <param name="actor">The acting employee and their administrator standing.</param>
    /// <param name="ancestry">Role assignments on the parent portfolio and program.</param>
    /// <param name="toStatus">The earlier status to return to. Must be a legal backward target.</param>
    /// <param name="reason">Why the project is being reverted. Required.</param>
    /// <param name="timestamp">The timestamp indicating when the transition occurred.</param>
    public Result RevertStatus(
        PpmActor actor,
        ProjectAncestryRoles ancestry,
        ProjectStatus toStatus,
        string reason,
        Instant timestamp)
    {
        if (!CanManageProject(actor, ancestry))
        {
            return Result.Failure(UnauthorizedManageActorError);
        }

        if (!ProjectStatusLifecycle.IsBackwardTransition(Status, toStatus))
        {
            var targets = ProjectStatusLifecycle.BackwardTargetsFor(Status);

            return Result.Failure(targets.Count == 0
                ? $"A {Status} project cannot be reverted; it is already at the start of its lifecycle."
                : $"A {Status} project cannot be reverted to {toStatus}. It can be reverted to: {string.Join(", ", targets)}.");
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            return Result.Failure("A reason is required to revert a project's status.");
        }

        // A closed parent asserted on closing that none of its children were still open, and never
        // re-checks. Reopening underneath one would leave that assertion false. Portfolios have no
        // IsClosed — Closed and Archived are their equivalents. HasClosedParent mirrors these two checks
        // for the read side.
        if (Program?.IsClosed == true)
        {
            return Result.Failure(
                "This project belongs to a closed program. Reopen the program first.");
        }

        if (Portfolio?.Status is ProjectPortfolioStatus.Closed or ProjectPortfolioStatus.Archived)
        {
            return Result.Failure(
                "This project belongs to a closed portfolio. Reopen the portfolio first.");
        }

        var entryResult = CanEnterStatus(toStatus);
        if (entryResult.IsFailure)
        {
            return entryResult;
        }

        ChangeStatus(toStatus, actor, timestamp, reason);

        return Result.Success();
    }

    /// <summary>
    /// Whether the project currently satisfies the requirements for being in <paramref name="status"/>,
    /// independent of where it is coming from. Mirrors the preconditions on <see cref="Approve"/> and
    /// <see cref="Activate"/>.
    /// </summary>
    private Result CanEnterStatus(ProjectStatus status)
    {
        if (ProjectStatusLifecycle.CanEnter(status, ProjectLifecycleId.HasValue, DateRange is not null))
        {
            return Result.Success();
        }

        // CanEnter returns only a yes or no, so the message naming the missing requirement is built here.
        return status switch
        {
            ProjectStatus.Approved =>
                Result.Failure("A project lifecycle must be assigned before the project can be approved."),
            ProjectStatus.Active =>
                Result.Failure("The project must have a start and end date before it can be activated."),
            _ => Result.Failure($"The project does not meet the requirements to be {status}.")
        };
    }

    /// <summary>
    /// The earlier statuses this project can actually be reverted to right now — the lifecycle's backward
    /// targets, minus any whose entry requirements the project does not currently meet.
    /// </summary>
    /// <remarks>
    /// A project cancelled straight from Proposed, for instance, can only return to Proposed until a
    /// lifecycle and dates are assigned.
    /// </remarks>
    public IReadOnlyList<ProjectStatus> RevertableStatuses() =>
        ProjectStatusLifecycle.RevertableStatuses(Status, ProjectLifecycleId.HasValue, DateRange is not null);

    /// <summary>
    /// Moves the project to a new status and appends the matching history row. Every status transition
    /// goes through here so that a change cannot be made without being recorded.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// Thrown by <see cref="ProjectStatusHistory"/> when the project is already in
    /// <paramref name="toStatus"/>. Each calling method rejects its own target status, so reaching that
    /// point is a defect in the caller rather than a rule a user can break.
    /// </exception>
    private void ChangeStatus(ProjectStatus toStatus, PpmActor actor, Instant timestamp, string? reason = null)
    {
        // Constructed before anything is mutated: ProjectStatusHistory throws on a transition that records
        // no movement, and the count must never advance without a row.
        var entry = new ProjectStatusHistory(
            Id,
            Status,
            toStatus,
            actor.UserId,
            actor.EmployeeIdOrNull,
            timestamp,
            ProjectStatusHistorySource.Recorded,
            reason,
            StatusTransitionCount + 1);

        var fromStatus = Status;

        StatusTransitionCount++;
        Status = toStatus;

        _statusHistory.Add(entry);

        // The event carries the history row's id as its own, so the transition and its record share one
        // identity and replaying history rows into the activity log cannot duplicate a transition that
        // already raised this event.
        Raise(new ProjectStatusChangedEventV2(
            entry.Id,
            Id,
            Key,
            fromStatus.ToString(),
            ProjectStatusLifecycle.CategoryOf(fromStatus),
            toStatus.ToString(),
            ProjectStatusLifecycle.CategoryOf(toStatus),
            ProjectStatusLifecycle.IsBackwardTransition(fromStatus, toStatus),
            reason,
            entry.Sequence,
            actor.ToEventActor(),
            timestamp));
    }

    #endregion Lifecycle

    /// <summary>
    /// Checks if the portfolio is active on the specified date.
    /// </summary>
    public bool IsActiveOn(LocalDate date)
    {
        Guard.Against.Null(date, nameof(date));

        return DateRange is not null && DateRange.IsActiveOn(date);
    }

    #region Tasks

    /// <summary>
    /// Creates a new project task with the specified details and adds it to the project.
    /// A lifecycle must be assigned before tasks can be created. The parentId can reference either
    /// a project stage (for root-level tasks) or an existing task (for child tasks).
    /// </summary>
    /// <param name="actor">The acting employee and their administrator standing; creating a task takes delivery leadership.</param>
    /// <param name="ancestry">Role assignments on the parent portfolio and program.</param>
    /// <param name="nextNumber">The next available task number to assign to the new task.</param>
    /// <param name="name">The name of the task. Cannot be null or empty.</param>
    /// <param name="description">An optional description providing additional details about the task.</param>
    /// <param name="type">The type of the task to create (Task or Milestone).</param>
    /// <param name="status">The initial status to assign to the new task.</param>
    /// <param name="priority">The priority level of the task.</param>
    /// <param name="progress">The current progress of the task, or null if not specified.</param>
    /// <param name="parentId">The ID of the parent stage or task. If it matches a stage, the task becomes a root task
    /// in that stage. If it matches a task, the new task becomes a child of that task and inherits the stage.</param>
    /// <param name="plannedDateRange">The planned date range for the task, or null if not specified.</param>
    /// <param name="plannedDate">The planned date for the task, or null if not specified.</param>
    /// <param name="estimatedEffortHours">The estimated effort required to complete the task, in hours.</param>
    /// <param name="roles">A mapping of task roles to sets of employee identifiers assigned to each role.</param>
    /// <returns>A result containing the newly created project task if successful; otherwise, a failure result.</returns>
    public Result<ProjectTask> CreateTask(
        PpmActor actor,
        ProjectAncestryRoles ancestry,
        int nextNumber,
        string name,
        string? description,
        ProjectTaskType type,
        Enums.TaskStatus status,
        TaskPriority priority,
        Progress? progress,
        Guid parentId,
        FlexibleDateRange? plannedDateRange,
        LocalDate? plannedDate,
        decimal? estimatedEffortHours,
        Dictionary<TaskRole, HashSet<Guid>>? roles)
    {
        if (!CanManageProject(actor, ancestry))
        {
            return Result.Failure<ProjectTask>(UnauthorizedManageActorError);
        }

        if (Key is null)
        {
            return Result.Failure<ProjectTask>("Project must have a key before tasks can be created.");
        }

        if (!ProjectLifecycleId.HasValue)
        {
            return Result.Failure<ProjectTask>("A lifecycle must be assigned before tasks can be created.");
        }

        // parentId may name a stage or a task.
        var resolveResult = ResolveParent(parentId);
        if (resolveResult.IsFailure)
        {
            return Result.Failure<ProjectTask>(resolveResult.Error);
        }

        var (stage, parentTask) = resolveResult.Value;
        var projectStageId = stage.Id;
        Guid? taskParentId = parentTask?.Id;

        // Root tasks are ordered within their stage, child tasks within their parent.
        var siblings = taskParentId.HasValue
            ? _tasks.Where(t => t.ParentId == taskParentId)
            : _tasks.Where(t => t.ParentId is null && t.ProjectStageId == projectStageId);
        var order = siblings.Any() ? siblings.Max(t => t.Order) + 1 : 1;

        var task = ProjectTask.Create(
            Id,
            new ProjectTaskKey(Key, nextNumber),
            name,
            description,
            type,
            status,
            priority,
            progress,
            order,
            taskParentId,
            projectStageId,
            plannedDateRange,
            plannedDate,
            estimatedEffortHours,
            roles);

        _tasks.Add(task);

        // Attaching here is all the linking a new task needs; nothing else in the tree moved. Do not rebuild the
        // whole tree here: doing so on every creation makes a project's tasks cost the square of their number.
        parentTask?.AddChild(task);

        RecalculateAncestorsForTask(task);

        return Result.Success(task);
    }

    /// <summary>
    /// Changes the placement of a task within the project hierarchy. The newParentId can reference
    /// either a project stage (moving the task to root level in that stage) or another task (making it a child).
    /// When a task moves across stages, all its descendants are updated to the new stage. Needs every task with its
    /// active <see cref="ProjectTask.Successors"/> loaded: a move that would close a dependency loop is refused.
    /// </summary>
    /// <param name="actor">The acting employee and their administrator standing; moving a task takes delivery leadership.</param>
    /// <param name="ancestry">Role assignments on the parent portfolio and program.</param>
    /// <param name="taskId">The ID of the task to move.</param>
    /// <param name="newParentId">The ID of the target stage or parent task.</param>
    /// <param name="order">The desired position within the new parent's children, or null to append at the end.</param>
    public Result ChangeTaskPlacement(PpmActor actor, ProjectAncestryRoles ancestry, Guid taskId, Guid newParentId, int? order)
    {
        if (!CanManageProject(actor, ancestry))
        {
            return Result.Failure(UnauthorizedManageActorError);
        }

        return PlaceTask(taskId, newParentId, order);
    }

    /// <summary>
    /// Checks that <paramref name="task"/> may sit under <paramref name="newParentId"/>, a stage or a task, without
    /// changing anything, and returns the stage and parent task it would sit under. A parent change is checked against
    /// the task's dependencies, so a refused move gives the reason that applies first: an unknown or milestone parent,
    /// a parent among the task's own subtasks, and only then a dependency loop.
    /// </summary>
    private Result<(ProjectStage Stage, ProjectTask? ParentTask)> ValidateMove(ProjectTask task, Guid newParentId)
    {
        var resolveResult = ResolveParent(newParentId);
        if (resolveResult.IsFailure)
        {
            return resolveResult;
        }

        var newParentTask = resolveResult.Value.Item2;
        if (newParentTask?.Type == ProjectTaskType.Milestone)
        {
            return Result.Failure<(ProjectStage, ProjectTask?)>("Milestones cannot have child tasks.");
        }

        if (newParentTask is not null && newParentTask.Id == task.Id)
        {
            return Result.Failure<(ProjectStage, ProjectTask?)>("A task cannot be its own parent.");
        }
        if (newParentTask is not null && task.IsDescendantOf(newParentTask.Id))
        {
            return Result.Failure<(ProjectStage, ProjectTask?)>("A task cannot be moved under one of its descendants.");
        }

        if (task.ParentId != newParentTask?.Id)
        {
            var dependencyResult = CheckDependenciesAfterMove(task, newParentTask?.Id);
            if (dependencyResult.IsFailure)
            {
                return Result.Failure<(ProjectStage, ProjectTask?)>(dependencyResult.Error);
            }
        }

        return resolveResult;
    }

    /// <summary>
    /// Moves a task once the caller has been authorized; shared by <see cref="ChangeTaskPlacement"/> and
    /// <see cref="UpdateTask"/>.
    /// </summary>
    private Result PlaceTask(Guid taskId, Guid newParentId, int? order)
    {
        var task = _tasks.FirstOrDefault(t => t.Id == taskId);
        if (task is null)
        {
            return Result.Failure("Task not found.");
        }

        if (order.HasValue && order.Value < 1)
        {
            return Result.Failure("Order must be greater than zero.");
        }

        var moveResult = ValidateMove(task, newParentId);
        if (moveResult.IsFailure)
        {
            return Result.Failure(moveResult.Error);
        }

        var (targetStage, newParentTask) = moveResult.Value;
        Guid? newTaskParentId = newParentTask?.Id;
        var newStageId = targetStage.Id;

        var origParentId = task.ParentId;
        var origStageId = task.ProjectStageId;
        var isChangingParent = origParentId != newTaskParentId;
        var isChangingStage = origStageId != newStageId;

        var siblingsQuery = newTaskParentId.HasValue
            ? _tasks.Where(t => t.ParentId == newTaskParentId)
            : _tasks.Where(t => t.ParentId is null && t.ProjectStageId == newStageId);

        if (!isChangingParent)
        {
            siblingsQuery = siblingsQuery.Where(t => t.Id != taskId);
        }

        var childrenCount = siblingsQuery.Count() + 1;
        var newOrder = Math.Min(order ?? childrenCount, childrenCount);

        Result changeResult;
        if (isChangingParent)
        {
            if (origParentId.HasValue)
            {
                var oldParent = _tasks.FirstOrDefault(t => t.Id == origParentId);
                oldParent?.RemoveChild(task);
            }

            // Shift siblings in target to make room
            foreach (var sibling in siblingsQuery.Where(t => t.Order >= newOrder))
            {
                sibling.ChangeOrder(sibling.Order + 1);
            }

            changeResult = task.ChangeParent(newTaskParentId, newOrder);

            newParentTask?.AddChild(task);

            if (isChangingStage)
            {
                task.ChangeStage(newStageId);
                foreach (var descendant in GetDescendants(task))
                {
                    descendant.ChangeStage(newStageId);
                }
            }

            if (origParentId.HasValue)
            {
                ResetOrderForChildTasks(origParentId);
            }
            else
            {
                ResetOrderForRootTasksInStage(origStageId);
            }
        }
        else if (isChangingStage)
        {
            // Same parent (null) but different stage: a root task moving between stages.
            foreach (var sibling in siblingsQuery.Where(t => t.Order >= newOrder))
            {
                sibling.ChangeOrder(sibling.Order + 1);
            }

            task.ChangeStage(newStageId);
            task.ChangeOrder(newOrder);
            foreach (var descendant in GetDescendants(task))
            {
                descendant.ChangeStage(newStageId);
            }

            ResetOrderForRootTasksInStage(origStageId);
        }
        else
        {
            // Same parent, same stage: a reorder only.
            var previousOrder = task.Order;

            if (newOrder == previousOrder)
                return Result.Success();

            if (newOrder < previousOrder)
            {
                foreach (var sibling in siblingsQuery.Where(t => t.Order >= newOrder && t.Order < previousOrder))
                {
                    sibling.ChangeOrder(sibling.Order + 1);
                }
            }
            else
            {
                foreach (var sibling in siblingsQuery.Where(t => t.Order > previousOrder && t.Order <= newOrder))
                {
                    sibling.ChangeOrder(sibling.Order - 1);
                }
            }

            changeResult = task.ChangeOrder(newOrder);
            if (changeResult.IsFailure)
            {
                return changeResult;
            }
        }

        LinkTaskParents();
        RecalculateAncestorsForTask(task);

        return Result.Success();
    }

    /// <summary>
    /// Deletes the task with the specified identifier if it has no child tasks or active dependencies.
    /// </summary>
    /// <remarks>A task cannot be deleted if it has child tasks or if it has active dependencies. Remove all
    /// child tasks and dependencies before attempting to delete the task. Requires the task's
    /// <see cref="ProjectTask.Children"/>, <see cref="ProjectTask.Successors"/> and
    /// <see cref="ProjectTask.Predecessors"/> to be loaded: unloaded, they read as empty and the task is deleted
    /// when it should be refused.</remarks>
    /// <param name="actor">The acting employee and their administrator standing; deleting a task takes delivery leadership.</param>
    /// <param name="ancestry">Role assignments on the parent portfolio and program.</param>
    /// <param name="taskId">The unique identifier of the task to delete.</param>
    /// <returns>A Result indicating whether the deletion was successful. Returns a failure result if the actor may not
    /// manage the project, the task does not exist, has child tasks, or has active dependencies.</returns>
    public Result DeleteTask(PpmActor actor, ProjectAncestryRoles ancestry, Guid taskId)
    {
        if (!CanManageProject(actor, ancestry))
        {
            return Result.Failure(UnauthorizedManageActorError);
        }

        var task = _tasks.FirstOrDefault(t => t.Id == taskId);
        if (task is null)
        {
            return Result.Failure("Task not found.");
        }

        if (task.Children.Count > 0)
        {
            return Result.Failure("Cannot delete a task with children. Delete child tasks first.");
        }

        if (task.Successors.Any(d => d.IsActive) || task.Predecessors.Any(d => d.IsActive))
        {
            return Result.Failure("Cannot delete a task with active dependencies. Remove dependencies first.");
        }

        var parentId = task.ParentId;

        // The database cascades a task's links; this keeps loaded deliverables in step.
        foreach (var link in task.DeliverableLinks.ToList())
            Unlink(link, _deliverables.FirstOrDefault(d => d.Id == link.ProjectDeliverableId), task);

        _tasks.Remove(task);

        ResetOrderForChildTasks(parentId);

        return Result.Success();
    }

    /// <summary>
    /// Reconstructs the in-memory parent-child tree navigation structure for all tasks.
    /// </summary>
    public void LinkTaskParents()
    {
        // Index once; do not search per task inside the loop, which makes this quadratic.
        var tasksById = _tasks.ToDictionary(t => t.Id);

        foreach (var t in _tasks)
        {
            t.ClearChildren();
        }
        foreach (var t in _tasks)
        {
            if (t.ParentId is { } parentId && tasksById.TryGetValue(parentId, out var parent))
            {
                parent.AddChild(t);
            }
        }
    }

    /// <summary>
    /// Updates a task's planned dates and runs hierarchical date rollup recalculations. Changing a task's dates takes
    /// delivery leadership.
    /// </summary>
    /// <param name="actor">The acting employee and their administrator standing.</param>
    /// <param name="ancestry">Role assignments on the parent portfolio and program.</param>
    /// <param name="taskId">The task to update.</param>
    /// <param name="plannedDateRange">The planned range of a task, or null to clear it.</param>
    /// <param name="plannedDate">The planned date of a milestone.</param>
    /// <param name="parentChanging">True when the task is being moved too, which stops a range change from shifting its subtree.</param>
    public Result UpdateTaskDates(PpmActor actor, ProjectAncestryRoles ancestry, Guid taskId, FlexibleDateRange? plannedDateRange, LocalDate? plannedDate, bool parentChanging)
    {
        if (!CanManageProject(actor, ancestry))
        {
            return Result.Failure(UnauthorizedManageActorError);
        }

        return ApplyTaskDates(taskId, plannedDateRange, plannedDate, parentChanging);
    }

    private Result ApplyTaskDates(Guid taskId, FlexibleDateRange? plannedDateRange, LocalDate? plannedDate, bool parentChanging)
    {
        var task = _tasks.FirstOrDefault(t => t.Id == taskId);
        if (task is null)
        {
            return Result.Failure("Task not found.");
        }

        LinkTaskParents();

        var allowShift = !parentChanging;
        var result = task.ApplyPlannedDates(plannedDateRange, plannedDate, allowShift);
        if (result.IsFailure)
        {
            return result;
        }

        RecalculateAncestorsForTask(task);

        return Result.Success();
    }

    /// <summary>
    /// Updates a task on behalf of an actor, authorizing the change rather than the call: each requested value is
    /// compared with the current one. Changing a task's name, description, priority, planned dates, estimated effort,
    /// assignees or parent takes delivery leadership; changing only its status or progress takes leadership or being
    /// one of the task's assignees; changing nothing succeeds for anyone. A non-leader's call applies only status
    /// and progress.
    /// </summary>
    /// <remarks>
    /// Needs the project's tasks loaded with their <see cref="ProjectTask.Roles"/>, and their active
    /// <see cref="ProjectTask.Successors"/> when the parent may change: a move that would close a dependency loop is
    /// refused. A milestone's progress follows its
    /// status, so a requested progress is ignored for it. Deliverable links are set apart, by
    /// <see cref="SetTaskDeliverables"/>, which applies the same change-based rule.
    /// </remarks>
    /// <param name="actor">The acting employee and their administrator standing.</param>
    /// <param name="ancestry">Role assignments on the parent portfolio and program.</param>
    /// <param name="taskId">The task to update.</param>
    /// <param name="name">The task's name.</param>
    /// <param name="description">The task's description.</param>
    /// <param name="status">The task's status.</param>
    /// <param name="priority">The task's priority.</param>
    /// <param name="progress">The task's progress; required for a task of type Task.</param>
    /// <param name="parentId">The stage or task the task sits under; a different one moves it.</param>
    /// <param name="plannedDateRange">The planned range of a task.</param>
    /// <param name="plannedDate">The planned date of a milestone.</param>
    /// <param name="estimatedEffortHours">The estimated effort in hours.</param>
    /// <param name="roles">The task's complete role assignments; null leaves them as they are, an empty dictionary clears them.</param>
    /// <param name="timestamp">When the update happens.</param>
    public Result UpdateTask(
        PpmActor actor,
        ProjectAncestryRoles ancestry,
        Guid taskId,
        string name,
        string? description,
        Enums.TaskStatus status,
        TaskPriority priority,
        Progress? progress,
        Guid parentId,
        FlexibleDateRange? plannedDateRange,
        LocalDate? plannedDate,
        decimal? estimatedEffortHours,
        Dictionary<TaskRole, HashSet<Guid>>? roles,
        Instant timestamp)
    {
        Guard.Against.Null(actor, nameof(actor));

        var task = _tasks.FirstOrDefault(t => t.Id == taskId);
        if (task is null)
        {
            return Result.Failure("Task not found.");
        }

        var isTask = task.Type is ProjectTaskType.Task;
        if (isTask && progress is null)
        {
            return Result.Failure("Progress must be provided for task type 'Task'.");
        }

        var effectiveParentId = task.ParentId ?? task.ProjectStageId;
        var parentChanging = parentId != effectiveParentId;

        var leaderOnlyChanged = parentChanging
            || task.Name != name?.Trim()
            || task.Description != description
            || task.Priority != priority
            || task.EstimatedEffortHours != estimatedEffortHours
            || (isTask ? !Equals(task.PlannedDateRange, plannedDateRange) : task.PlannedDate != plannedDate)
            || (roles is not null && !task.HasRoles(roles));
        var statusOrProgressChanged = task.Status != status
            || (isTask && !Equals(task.Progress, progress));

        var isLeader = CanManageProject(actor, ancestry);
        if (!isLeader)
        {
            if (leaderOnlyChanged)
            {
                return Result.Failure(UnauthorizedManageActorError);
            }

            if (statusOrProgressChanged && !task.IsAssignedTo(actor.EmployeeId))
            {
                return Result.Failure(UnauthorizedTaskStatusError);
            }
        }

        if (isLeader && parentChanging)
        {
            // Checked before anything changes, so a refused move leaves the task as it was.
            var moveResult = ValidateMove(task, parentId);
            if (moveResult.IsFailure)
                return Result.Failure(moveResult.Error);
        }

        if (isLeader)
        {
            var details = task.UpdateDetails(name!, description, priority);
            if (details.IsFailure)
                return details;
        }

        var statusResult = task.UpdateStatus(status, timestamp);
        if (statusResult.IsFailure)
            return statusResult;

        if (isTask)
        {
            var progressResult = task.UpdateProgress(progress!);
            if (progressResult.IsFailure)
                return progressResult;
        }

        if (!isLeader)
        {
            return Result.Success();
        }

        var effortResult = task.UpdateEffort(estimatedEffortHours);
        if (effortResult.IsFailure)
            return effortResult;

        var datesResult = ApplyTaskDates(taskId, plannedDateRange, plannedDate, parentChanging);
        if (datesResult.IsFailure)
            return datesResult;

        if (parentChanging)
        {
            var placementResult = PlaceTask(taskId, parentId, null);
            if (placementResult.IsFailure)
                return placementResult;
        }

        return roles is null ? Result.Success() : task.UpdateRoles(roles);
    }

    /// <summary>
    /// Makes one task a predecessor of another, on behalf of an actor who must be authorized to manage the project.
    /// Needs every task with its active <see cref="ProjectTask.Successors"/> loaded: a dependency that would close a
    /// loop, or join a task to its own summary task, is refused, which only the whole plan can show.
    /// </summary>
    /// <param name="actor">The acting employee and their administrator standing.</param>
    /// <param name="ancestry">Role assignments on the parent portfolio and program.</param>
    /// <param name="predecessorId">The task that must finish first.</param>
    /// <param name="successorId">The task that waits.</param>
    public Result AddTaskDependency(PpmActor actor, ProjectAncestryRoles ancestry, Guid predecessorId, Guid successorId)
    {
        if (!CanManageProject(actor, ancestry))
        {
            return Result.Failure(UnauthorizedManageActorError);
        }

        var predecessor = _tasks.FirstOrDefault(t => t.Id == predecessorId);
        if (predecessor is null)
        {
            return Result.Failure("Predecessor task not found");
        }

        var successor = _tasks.FirstOrDefault(t => t.Id == successorId);
        if (successor is null)
        {
            return Result.Failure("Successor task not found");
        }

        if (predecessorId == successorId)
        {
            return Result.Failure("A task cannot depend on itself.");
        }

        var plan = PlanShape();
        var links = ActiveDependencies();
        var proposed = new TaskDependencyRules.Link(predecessorId, successorId);
        if (TaskDependencyRules.WithinOneBranch(plan)(proposed))
        {
            return Result.Failure("A task cannot depend on its own summary task or subtask.");
        }

        if (TaskDependencyRules.CreatesLoop(plan, links, plan, [.. links, proposed]))
        {
            return Result.Failure($"{successor.Key} already leads back to {predecessor.Key}, so this dependency would create a loop.");
        }

        return predecessor.AddDependency(successor);
    }

    /// <summary>Each task's place in the plan, with <paramref name="movedTaskId"/> under <paramref name="newParentId"/>.</summary>
    private List<TaskDependencyRules.PlanTask> PlanShape(Guid? movedTaskId = null, Guid? newParentId = null) =>
        [.. _tasks.Select(t => new TaskDependencyRules.PlanTask(t.Id, t.Id == movedTaskId ? newParentId : t.ParentId))];

    /// <summary>The plan's active dependencies, as far as the tasks' successors are loaded.</summary>
    private List<TaskDependencyRules.Link> ActiveDependencies() =>
        [.. _tasks.SelectMany(t => t.Successors.Where(d => d.IsActive))
            .Select(d => new TaskDependencyRules.Link(d.PredecessorId, d.SuccessorId))];

    /// <summary>
    /// Refuses moving <paramref name="task"/> under <paramref name="newParentId"/> when its dependencies would then
    /// close a loop, or join it or a subtask to a new summary task above it.
    /// </summary>
    private Result CheckDependenciesAfterMove(ProjectTask task, Guid? newParentId)
    {
        var links = ActiveDependencies();
        if (links.Count == 0)
        {
            return Result.Success();
        }

        var before = PlanShape();
        var after = PlanShape(task.Id, newParentId);

        var withinBefore = TaskDependencyRules.WithinOneBranch(before);
        var withinAfter = TaskDependencyRules.WithinOneBranch(after);
        if (links.Any(l => withinAfter(l) && !withinBefore(l)))
        {
            return Result.Failure($"Moving {task.Key} there would leave a task depending on its own summary task or subtask.");
        }

        return TaskDependencyRules.CreatesLoop(before, links, after, links)
            ? Result.Failure($"Moving {task.Key} there would create a dependency loop.")
            : Result.Success();
    }

    /// <summary>
    /// Removes a dependency between two tasks, on behalf of an actor who must be authorized to manage the project.
    /// Needs the predecessor's <see cref="ProjectTask.Successors"/> loaded.
    /// </summary>
    /// <param name="actor">The acting employee and their administrator standing.</param>
    /// <param name="ancestry">Role assignments on the parent portfolio and program.</param>
    /// <param name="predecessorId">The task that had to finish first.</param>
    /// <param name="successorId">The task that waited.</param>
    /// <param name="timestamp">When the dependency is removed.</param>
    public Result RemoveTaskDependency(PpmActor actor, ProjectAncestryRoles ancestry, Guid predecessorId, Guid successorId, Instant timestamp)
    {
        if (!CanManageProject(actor, ancestry))
        {
            return Result.Failure(UnauthorizedManageActorError);
        }

        var predecessor = _tasks.FirstOrDefault(t => t.Id == predecessorId);
        return predecessor is null
            ? Result.Failure("Predecessor task not found")
            : predecessor.RemoveDependency(successorId, timestamp);
    }

    /// <summary>
    /// Updates a stage of the plan on behalf of an actor who must be authorized to manage the project. Needs the
    /// stage's roles loaded, and the tasks: the planned dates must still contain every dated root task.
    /// </summary>
    /// <param name="actor">The acting employee and their administrator standing.</param>
    /// <param name="ancestry">Role assignments on the parent portfolio and program.</param>
    /// <param name="stageId">The stage to update.</param>
    /// <param name="description">The stage's new description.</param>
    /// <param name="status">The stage's new status.</param>
    /// <param name="dateRange">The stage's planned dates, or null to clear them.</param>
    /// <param name="progress">The stage's progress.</param>
    /// <param name="roles">The stage's replacement role assignments, or null to leave them as they are.</param>
    public Result UpdateStage(
        PpmActor actor,
        ProjectAncestryRoles ancestry,
        Guid stageId,
        string description,
        Enums.TaskStatus status,
        FlexibleDateRange? dateRange,
        Progress progress,
        Dictionary<ProjectStageRole, HashSet<Guid>>? roles)
    {
        if (!CanManageProject(actor, ancestry))
        {
            return Result.Failure(UnauthorizedManageActorError);
        }

        var stage = _stages.FirstOrDefault(p => p.Id == stageId);
        if (stage is null)
        {
            return Result.Failure("Stage not found.");
        }

        var result = stage.UpdateDescription(description);
        if (result.IsFailure)
            return result;

        result = stage.UpdateStatus(status);
        if (result.IsFailure)
            return result;

        result = UpdateStageDates(stageId, dateRange);
        if (result.IsFailure)
            return result;

        result = stage.UpdateProgress(progress);
        if (result.IsFailure)
            return result;

        return roles is null ? Result.Success() : stage.UpdateRoles(roles);
    }

    /// <summary>
    /// Sets a stage's status on behalf of an actor who must be authorized to manage the project.
    /// </summary>
    /// <param name="actor">The acting employee and their administrator standing.</param>
    /// <param name="ancestry">Role assignments on the parent portfolio and program.</param>
    /// <param name="stageId">The stage to update.</param>
    /// <param name="status">The stage's new status.</param>
    public Result UpdateStageStatus(PpmActor actor, ProjectAncestryRoles ancestry, Guid stageId, Enums.TaskStatus status)
    {
        if (!CanManageProject(actor, ancestry))
        {
            return Result.Failure(UnauthorizedManageActorError);
        }

        var stage = _stages.FirstOrDefault(p => p.Id == stageId);
        return stage is null ? Result.Failure("Stage not found.") : stage.UpdateStatus(status);
    }

    /// <summary>
    /// Updates a stage's planned dates, validating that it contains all dated root tasks.
    /// </summary>
    internal Result UpdateStageDates(Guid stageId, FlexibleDateRange? dateRange)
    {
        var stage = _stages.FirstOrDefault(p => p.Id == stageId);
        if (stage is null)
        {
            return Result.Failure("Stage not found.");
        }

        var rootTasks = _tasks.Where(t => t.ProjectStageId == stageId && t.ParentId == null);
        return stage.UpdatePlannedDates(dateRange, rootTasks);
    }

    /// <summary>
    /// Recalculates all parent task and stage date ranges recursively up the ancestor chain starting from the given task.
    /// </summary>
    public void RecalculateAncestorsForTask(ProjectTask task)
    {
        var current = task.Parent;
        while (current is not null)
        {
            current.RecalculateDatesFromChildren();
            current = current.Parent;
        }

        var stage = _stages.FirstOrDefault(p => p.Id == task.ProjectStageId);
        if (stage is not null)
        {
            RecalculateStageDatesFromRootTasks(stage);
        }
    }

    private void RecalculateStageDatesFromRootTasks(ProjectStage stage)
    {
        var rootTasks = _tasks.Where(t => t.ProjectStageId == stage.Id && t.ParentId == null);
        LocalDate? childrenStart = null;
        LocalDate? childrenEnd = null;
        bool hasOpenEndedChild = false;

        foreach (var task in rootTasks)
        {
            if (task.Type == ProjectTaskType.Milestone)
            {
                if (task.PlannedDate.HasValue)
                {
                    childrenStart = childrenStart is null ? task.PlannedDate.Value : LocalDate.Min(childrenStart.Value, task.PlannedDate.Value);
                    childrenEnd = childrenEnd is null ? task.PlannedDate.Value : LocalDate.Max(childrenEnd.Value, task.PlannedDate.Value);
                }
            }
            else
            {
                if (task.PlannedDateRange is not null)
                {
                    childrenStart = childrenStart is null ? task.PlannedDateRange.Start : LocalDate.Min(childrenStart.Value, task.PlannedDateRange.Start);
                    if (task.PlannedDateRange.End.HasValue)
                    {
                        childrenEnd = childrenEnd is null ? task.PlannedDateRange.End.Value : LocalDate.Max(childrenEnd.Value, task.PlannedDateRange.End.Value);
                    }
                    else
                    {
                        hasOpenEndedChild = true;
                    }
                }
            }
        }

        if (!childrenStart.HasValue)
        {
            return;
        }

        LocalDate? finalChildrenEnd = hasOpenEndedChild ? null : childrenEnd;

        if (stage.DateRange is null)
        {
            stage.UpdatePlannedDates(new FlexibleDateRange(childrenStart.Value, finalChildrenEnd));
        }
        else
        {
            var newStart = LocalDate.Min(stage.DateRange.Start, childrenStart.Value);
            LocalDate? newEnd;
            if (stage.DateRange.End is null || finalChildrenEnd is null)
            {
                newEnd = null;
            }
            else
            {
                newEnd = LocalDate.Max(stage.DateRange.End.Value, finalChildrenEnd.Value);
            }

            if (newStart != stage.DateRange.Start || newEnd != stage.DateRange.End)
            {
                stage.UpdatePlannedDates(new FlexibleDateRange(newStart, newEnd));
            }
        }
    }

    /// <summary>
    /// Resolves a parentId to either a stage (root task) or a parent task (child task).
    /// Returns the resolved stage and optional parent task.
    /// </summary>
    private Result<(ProjectStage Stage, ProjectTask? ParentTask)> ResolveParent(Guid parentId)
    {
        var stage = _stages.FirstOrDefault(p => p.Id == parentId);
        if (stage is not null)
        {
            return Result.Success<(ProjectStage, ProjectTask?)>((stage, null));
        }

        var parentTask = _tasks.FirstOrDefault(t => t.Id == parentId);
        if (parentTask is null)
        {
            return Result.Failure<(ProjectStage, ProjectTask?)>("The specified parent was not found. It must be a valid stage or task within this project.");
        }

        var taskStage = _stages.FirstOrDefault(p => p.Id == parentTask.ProjectStageId);
        if (taskStage is null)
        {
            return Result.Failure<(ProjectStage, ProjectTask?)>("Unable to resolve the stage for the parent task.");
        }

        return Result.Success<(ProjectStage, ProjectTask?)>((taskStage, parentTask));
    }

    private List<ProjectTask> GetDescendants(ProjectTask task)
    {
        var descendants = new List<ProjectTask>();
        var queue = new Queue<Guid>();
        queue.Enqueue(task.Id);

        while (queue.Count > 0)
        {
            var parentId = queue.Dequeue();
            foreach (var child in _tasks.Where(t => t.ParentId == parentId))
            {
                descendants.Add(child);
                queue.Enqueue(child.Id);
            }
        }

        return descendants;
    }

    private void ResetOrderForRootTasksInStage(Guid stageId)
    {
        var siblings = _tasks.Where(t => t.ParentId is null && t.ProjectStageId == stageId).OrderBy(t => t.Order);
        int order = 1;
        foreach (var sibling in siblings)
        {
            sibling.ChangeOrder(order);
            order++;
        }
    }

    // TODO: move to ProjectTask so a parent resets its own children; root tasks, which have no parent, block it.
    private void ResetOrderForChildTasks(Guid? parentId)
    {
        var siblings = parentId.HasValue
            ? _tasks.Where(t => t.ParentId == parentId.Value)
            : _tasks.Where(t => t.ParentId is null);
        if (siblings.Any())
        {
            int order = 1;
            foreach (var sibling in siblings.OrderBy(t => t.Order))
            {
                sibling.ChangeOrder(order);
                order++;
            }
        }
    }

    #endregion Tasks

    #region Scoring

    private const string UnauthorizedScoreActorError =
        "Only the project's owner or manager — or the parent portfolio's or program's owner or manager — may score this project.";

    /// <summary>
    /// Records a new score on behalf of an actor who must be authorized to manage the project. Honours the
    /// domain-wide PPM administrator grant.
    /// </summary>
    /// <param name="model">The current version of the scoring model assigned to the project's portfolio, read with its family.</param>
    /// <param name="ratingValuesByCriterionId">The numeric rating value for each criterion, keyed by criterion ID.</param>
    /// <param name="selectedLevels">For scale-rated criteria, the selected (level id, label) keyed by criterion ID.</param>
    /// <param name="actor">The acting employee and their administrator standing.</param>
    /// <param name="ancestry">Role assignments on the parent portfolio and program.</param>
    /// <param name="timestamp">The current time.</param>
    public Result<ProjectScore> RecordScore(
        ScoringModel model,
        IReadOnlyDictionary<Guid, decimal> ratingValuesByCriterionId,
        IReadOnlyDictionary<Guid, (Guid LevelId, string Label)>? selectedLevels,
        PpmActor actor,
        ProjectAncestryRoles ancestry,
        Instant timestamp)
    {
        if (!CanManageProject(actor, ancestry))
        {
            return Result.Failure<ProjectScore>(UnauthorizedScoreActorError);
        }

        return RecordScoreCore(model, ratingValuesByCriterionId, selectedLevels, actor, timestamp);
    }

    /// <summary>
    /// Records the score once authorization has been established by a calling overload. Never call this
    /// without having checked <see cref="CanManageProject(PpmActor, ProjectAncestryRoles)"/> first.
    /// </summary>
    private Result<ProjectScore> RecordScoreCore(
        ScoringModel model,
        IReadOnlyDictionary<Guid, decimal> ratingValuesByCriterionId,
        IReadOnlyDictionary<Guid, (Guid LevelId, string Label)>? selectedLevels,
        PpmActor actor,
        Instant timestamp)
    {
        Guard.Against.Null(model, nameof(model));
        Guard.Against.Null(ratingValuesByCriterionId, nameof(ratingValuesByCriterionId));

        var calculation = model.CalculateScore(ratingValuesByCriterionId);
        if (calculation.IsFailure)
        {
            return Result.Failure<ProjectScore>(calculation.Error);
        }

        var family = model.RequireFamily();
        var sequence = _scores.Count == 0 ? 1 : _scores.Max(s => s.Sequence) + 1;

        var score = ProjectScore.CreateSnapshot(
            Id,
            model,
            calculation.Value,
            ratingValuesByCriterionId,
            selectedLevels,
            actor.EmployeeId,
            timestamp,
            sequence);

        _scores.Add(score);

        CurrentScore = new ScoreSummary(
            calculation.Value.PrimaryValue,
            timestamp,
            actor.EmployeeId,
            model.Id,
            family.Name);

        Raise(new ProjectScoreRecordedEventV2(
            Id,
            Key,
            score.Id,
            model.Id,
            family.Name,
            model.Version,
            calculation.Value.PrimaryValue,
            sequence,
            actor.EmployeeId,
            actor.ToEventActor(),
            timestamp));

        return Result.Success(score);
    }

    #endregion Scoring

    #region Health Checks

    private const string UnauthorizedHealthCheckActorError =
        "Only the project's owner or manager — or the parent portfolio's or program's owner or manager — may manage health checks.";

    /// <summary>
    /// Adds a health check on behalf of an actor who must be authorized to manage the project. Honours the
    /// domain-wide PPM administrator grant.
    /// </summary>
    /// <param name="status">The health status of the new check.</param>
    /// <param name="actor">The acting employee and their administrator standing.</param>
    /// <param name="ancestry">Role assignments on the parent portfolio and program.</param>
    /// <param name="expiration">The expiration time of the health check.</param>
    /// <param name="note">An optional note for the health check.</param>
    /// <param name="now">The current time.</param>
    public Result<ProjectHealthCheck> AddHealthCheck(
        HealthStatus status,
        PpmActor actor,
        ProjectAncestryRoles ancestry,
        Instant expiration,
        string? note,
        Instant now)
    {
        if (!CanManageProject(actor, ancestry))
            return Result.Failure<ProjectHealthCheck>(UnauthorizedHealthCheckActorError);

        return AddHealthCheckCore(status, actor, expiration, note, now);
    }

    /// <summary>
    /// Adds the health check once authorization has been established by a calling overload.
    /// </summary>
    private Result<ProjectHealthCheck> AddHealthCheckCore(
        HealthStatus status,
        PpmActor actor,
        Instant expiration,
        string? note,
        Instant now)
    {
        if (expiration <= now)
            return Result.Failure<ProjectHealthCheck>("Expiration must be in the future.");

        var newCheck = new ProjectHealthCheck(Id, status, actor.EmployeeId, now, expiration, note);

        var report = new HealthReport<ProjectHealthCheck>(_healthChecks);
        report.Add(newCheck, now);

        _healthChecks.Add(newCheck);

        // From the stored check, not the arguments: the note is trimmed on the way in.
        Raise(new ProjectHealthCheckAddedEventV2(
            Id, Key, newCheck.Id, newCheck.Status, newCheck.Note, newCheck.Expiration, actor.EmployeeId, actor.ToEventActor(), now));

        return Result.Success(newCheck);
    }

    /// <summary>
    /// Updates a health check on behalf of an actor who must be authorized to manage the project. Honours
    /// the domain-wide PPM administrator grant.
    /// </summary>
    /// <param name="healthCheckId">The ID of the health check to update.</param>
    /// <param name="actor">The acting employee and their administrator standing.</param>
    /// <param name="ancestry">Role assignments on the parent portfolio and program.</param>
    /// <param name="status">The new health status.</param>
    /// <param name="expiration">The new expiration time.</param>
    /// <param name="note">An optional note for the health check.</param>
    /// <param name="now">The current time.</param>
    public Result<ProjectHealthCheck> UpdateHealthCheck(
        Guid healthCheckId,
        PpmActor actor,
        ProjectAncestryRoles ancestry,
        HealthStatus status,
        Instant expiration,
        string? note,
        Instant now)
    {
        if (!CanManageProject(actor, ancestry))
            return Result.Failure<ProjectHealthCheck>(UnauthorizedHealthCheckActorError);

        return UpdateHealthCheckCore(healthCheckId, status, expiration, note, now, actor);
    }

    /// <summary>
    /// Updates the health check once authorization has been established by a calling overload.
    /// </summary>
    private Result<ProjectHealthCheck> UpdateHealthCheckCore(
        Guid healthCheckId,
        HealthStatus status,
        Instant expiration,
        string? note,
        Instant now,
        PpmActor actor)
    {
        var healthCheck = _healthChecks.FirstOrDefault(h => h.Id == healthCheckId);
        if (healthCheck is null)
            return Result.Failure<ProjectHealthCheck>($"Health check {healthCheckId} not found on project {Id}.");

        // Compared after the update, never against the arguments: the note is trimmed on the way in.
        var before = (healthCheck.Status, healthCheck.Note, healthCheck.Expiration);

        var updateResult = healthCheck.Update(status, expiration, note, now);
        if (updateResult.IsFailure)
            return Result.Failure<ProjectHealthCheck>(updateResult.Error);

        if (before != (healthCheck.Status, healthCheck.Note, healthCheck.Expiration))
        {
            Raise(new ProjectHealthCheckUpdatedEventV2(
                Id, Key, healthCheck.Id,
                before.Status, before.Note, before.Expiration,
                healthCheck.Status, healthCheck.Note, healthCheck.Expiration,
                actor.ToEventActor(), now));
        }

        return Result.Success(healthCheck);
    }

    /// <summary>
    /// Removes a health check on behalf of an actor who must be authorized to manage the project. Honours
    /// the domain-wide PPM administrator grant.
    /// </summary>
    /// <param name="healthCheckId">The ID of the health check to remove.</param>
    /// <param name="actor">The acting employee and their administrator standing.</param>
    /// <param name="ancestry">Role assignments on the parent portfolio and program.</param>
    /// <param name="now">The current time.</param>
    public Result<ProjectHealthCheck> RemoveHealthCheck(
        Guid healthCheckId,
        PpmActor actor,
        ProjectAncestryRoles ancestry,
        Instant now)
    {
        if (!CanManageProject(actor, ancestry))
            return Result.Failure<ProjectHealthCheck>(UnauthorizedHealthCheckActorError);

        return RemoveHealthCheckCore(healthCheckId, actor, now);
    }

    /// <summary>
    /// Removes the health check once authorization has been established by a calling overload.
    /// </summary>
    private Result<ProjectHealthCheck> RemoveHealthCheckCore(Guid healthCheckId, PpmActor actor, Instant now)
    {
        var healthCheck = _healthChecks.FirstOrDefault(h => h.Id == healthCheckId);
        if (healthCheck is null)
            return Result.Failure<ProjectHealthCheck>($"Health check {healthCheckId} not found on project {Id}.");

        _healthChecks.Remove(healthCheck);

        Raise(new ProjectHealthCheckRemovedEventV2(
            Id, Key, healthCheck.Id, healthCheck.Status, actor.ToEventActor(), now));

        return Result.Success(healthCheck);
    }

    /// <summary>
    /// Read-side authorization predicate: returns true if the given employee may manage this project —
    /// the delivery-management capability shared by actions such as recording health checks and scores.
    /// Owner/Manager on the project itself OR on the parent portfolio OR on the parent program (when
    /// assigned) is sufficient. Sponsors and project Members are excluded — they do not run delivery.
    /// This overload ignores the PPM administrator grant; use the <see cref="PpmActor"/> overload
    /// wherever an actor is available.
    ///
    /// The aggregate's management methods enforce the same rule inline, so callers cannot bypass it;
    /// this method lets the API layer surface the decision to the UI as an action-availability hint.
    /// </summary>
    /// <param name="employeeId">The ID of the employee to check.</param>
    /// <param name="portfolioRoles">The roles of the employee in the portfolio.</param>
    /// <param name="programRoles">The roles of the employee in the program, if applicable.</param>
    /// <returns>True if the employee can manage the project; otherwise, false.</returns>
    public bool CanManageProject(
        Guid employeeId,
        IEnumerable<RoleAssignment<ProjectPortfolioRole>> portfolioRoles,
        IEnumerable<RoleAssignment<ProgramRole>>? programRoles)
    {
        if (_roles.Any(r => r.EmployeeId == employeeId && r.Role is ProjectRole.Owner or ProjectRole.Manager))
            return true;

        if (portfolioRoles.Any(r => r.EmployeeId == employeeId && r.Role is ProjectPortfolioRole.Owner or ProjectPortfolioRole.Manager))
            return true;

        if (programRoles is not null && programRoles.Any(r => r.EmployeeId == employeeId && r.Role is ProgramRole.Owner or ProgramRole.Manager))
            return true;

        return false;
    }

    /// <summary>
    /// Read-side authorization predicate honouring the domain-wide PPM administrator grant. Prefer this
    /// overload everywhere an actor is available; the role-only overload remains for read-side
    /// projections that evaluate membership in the database.
    /// </summary>
    /// <param name="actor">The acting employee and their administrator standing.</param>
    /// <param name="ancestry">Role assignments on the parent portfolio and program.</param>
    /// <returns>True if the actor may manage the project; otherwise, false.</returns>
    public bool CanManageProject(PpmActor actor, ProjectAncestryRoles ancestry)
    {
        Guard.Against.Null(actor, nameof(actor));
        Guard.Against.Null(ancestry, nameof(ancestry));

        return actor.IsPpmAdministrator
            || CanManageProject(actor.EmployeeId, ancestry.PortfolioRoles, ancestry.ProgramRoles);
    }

    #endregion Health Checks

    #region Deliverables

    private const string UnauthorizedDeliverableActorError =
        "Only the project's owner or manager — or the parent portfolio's or program's owner or manager — may manage its deliverables.";

    private const string ClosedProjectDeliverablesError =
        "The deliverables of a completed or canceled project cannot be changed.";

    /// <summary>
    /// Adds a deliverable, starting in the status meaning Not Started, on behalf of an actor who must be
    /// authorized to manage the project. Needs <see cref="Deliverables"/> loaded, to place it last.
    /// </summary>
    /// <param name="initialStatus">The status meaning Not Started in the deliverable workflow, resolved by the caller.</param>
    public Result<ProjectDeliverable> AddDeliverable(
        PpmActor actor,
        ProjectAncestryRoles ancestry,
        string name,
        string? description,
        string? acceptanceCriteria,
        Guid? ownerId,
        LocalDate? targetDate,
        StatusRef initialStatus,
        Instant timestamp)
    {
        Guard.Against.Null(initialStatus, nameof(initialStatus));
        if (initialStatus.Alias != (int)ProjectDeliverableStatusAlias.NotStarted)
            throw new ArgumentException("A deliverable starts in the status meaning Not Started.", nameof(initialStatus));

        if (!CanManageProject(actor, ancestry))
            return Result.Failure<ProjectDeliverable>(UnauthorizedDeliverableActorError);

        if (IsClosed)
            return Result.Failure<ProjectDeliverable>(ClosedProjectDeliverablesError);

        return AddDeliverableCore(name, description, acceptanceCriteria, ownerId, targetDate, initialStatus, reason: null, actor, timestamp);
    }

    /// <summary>
    /// Adds a deliverable in any status of its workflow, for an import bringing an existing project's
    /// deliverables across. Needs <see cref="Deliverables"/> loaded, to place it last.
    /// </summary>
    /// <remarks>
    /// A completed or canceled project accepts only a deliverable that is already closed — Accepted, Descoped or
    /// another Done or Removed status. The closed-project lock is for edits; bringing in a finished project's
    /// history is not one, but an open deliverable would leave a completed project with work outstanding.
    /// </remarks>
    /// <param name="status">A status of the deliverable workflow, resolved by the caller.</param>
    /// <param name="reason">Why it is in that status; required for a Removed one.</param>
    public Result<ProjectDeliverable> ImportDeliverable(
        PpmActor actor,
        ProjectAncestryRoles ancestry,
        string name,
        string? description,
        string? acceptanceCriteria,
        Guid? ownerId,
        LocalDate? targetDate,
        StatusRef status,
        string? reason,
        Instant timestamp)
    {
        Guard.Against.Null(status, nameof(status));

        if (!CanManageProject(actor, ancestry))
            return Result.Failure<ProjectDeliverable>(UnauthorizedDeliverableActorError);

        if (IsClosed && status.Category is StatusCategory.Proposed or StatusCategory.Active)
            return Result.Failure<ProjectDeliverable>(
                $"Project {Key} is {Status}, so its deliverables must be closed: '{status.Name}' is still open.");

        return AddDeliverableCore(name, description, acceptanceCriteria, ownerId, targetDate, status, reason, actor, timestamp);
    }

    /// <summary>Adds the deliverable once authorization and the project's state have been checked.</summary>
    private Result<ProjectDeliverable> AddDeliverableCore(
        string name,
        string? description,
        string? acceptanceCriteria,
        Guid? ownerId,
        LocalDate? targetDate,
        StatusRef status,
        string? reason,
        PpmActor actor,
        Instant timestamp)
    {
        var nameFree = CheckDeliverableNameIsFree(name, exceptId: null);
        if (nameFree.IsFailure)
            return Result.Failure<ProjectDeliverable>(nameFree.Error);

        var order = _deliverables.Count == 0 ? 1 : _deliverables.Max(d => d.Order) + 1;

        var created = ProjectDeliverable.Create(
            Id, name, description, acceptanceCriteria, order, ownerId, targetDate, status, reason,
            actor.EmployeeIdOrNull, actor.ToEventActor(), timestamp);
        if (created.IsFailure)
            return created;

        var deliverable = created.Value;
        _deliverables.Add(deliverable);

        // From the stored deliverable, not the arguments: the setters trim.
        Raise(new ProjectDeliverableAddedEvent(
            Id, Key, deliverable.Id, deliverable.Name, deliverable.Description, deliverable.AcceptanceCriteria,
            deliverable.Order, deliverable.OwnerId, deliverable.TargetDate, deliverable.StatusId, deliverable.StatusName,
            deliverable.StatusCategory, deliverable.StatusAlias, actor.ToEventActor(), timestamp));

        return deliverable;
    }

    /// <summary>
    /// Changes a deliverable's name, description, acceptance criteria, owner or target date, on behalf of an
    /// actor who must be authorized to manage the project. Needs <see cref="Deliverables"/> loaded, so a new
    /// name can be checked against the others.
    /// </summary>
    public Result<ProjectDeliverable> UpdateDeliverable(
        PpmActor actor,
        ProjectAncestryRoles ancestry,
        Guid deliverableId,
        string name,
        string? description,
        string? acceptanceCriteria,
        Guid? ownerId,
        LocalDate? targetDate,
        Instant timestamp)
    {
        var found = ManageableDeliverable(actor, ancestry, deliverableId);
        if (found.IsFailure)
            return found;

        var deliverable = found.Value;

        var nameFree = CheckDeliverableNameIsFree(name, exceptId: deliverable.Id);
        if (nameFree.IsFailure)
            return Result.Failure<ProjectDeliverable>(nameFree.Error);

        // Compared after assignment, never against the arguments: the setters trim.
        var before = deliverable.Details;
        deliverable.UpdateDetails(name, description, acceptanceCriteria, ownerId, targetDate);
        var after = deliverable.Details;

        if (before != after)
        {
            Raise(new ProjectDeliverableDetailsUpdatedEvent(Id, Key, deliverable.Id, after, before, actor.ToEventActor(), timestamp));
        }

        return deliverable;
    }

    /// <summary>
    /// Moves a deliverable to another status of its workflow — starting, accepting, descoping or reopening it —
    /// on behalf of an actor who must be authorized to manage the project. Needs that deliverable loaded.
    /// </summary>
    /// <param name="status">A status of the workflow governing deliverables, resolved by the caller.</param>
    /// <param name="reason">Why; required for a Removed status such as Descoped.</param>
    public Result<ProjectDeliverable> ChangeDeliverableStatus(
        PpmActor actor,
        ProjectAncestryRoles ancestry,
        Guid deliverableId,
        StatusRef status,
        string? reason,
        Instant timestamp)
    {
        Guard.Against.Null(status, nameof(status));

        var found = ManageableDeliverable(actor, ancestry, deliverableId);
        if (found.IsFailure)
            return found;

        var deliverable = found.Value;
        if (deliverable.StatusId == status.StatusId)
            return deliverable;

        var moved = MoveDeliverable(deliverable, status, reason, actor, timestamp);
        return moved.IsFailure
            ? Result.Failure<ProjectDeliverable>(moved.Error)
            : deliverable;
    }

    /// <summary>Moves a deliverable to another status and raises the change, once the caller has authorized it.</summary>
    private Result MoveDeliverable(ProjectDeliverable deliverable, StatusRef status, string? reason, PpmActor actor, Instant timestamp)
    {
        var (fromStatusId, fromStatusName, fromCategory, fromAlias) =
            (deliverable.StatusId, deliverable.StatusName, deliverable.StatusCategory, deliverable.StatusAlias);

        var moved = deliverable.MoveTo(status, reason, actor.EmployeeIdOrNull, actor.ToEventActor(), timestamp);
        if (moved.IsFailure)
            return moved;

        Raise(new ProjectDeliverableStatusChangedEvent(
            Id, Key, deliverable.Id,
            fromStatusId, fromStatusName, fromCategory, fromAlias,
            deliverable.StatusId, deliverable.StatusName, deliverable.StatusCategory, deliverable.StatusAlias,
            deliverable.StatusReason, actor.ToEventActor(), timestamp));

        return Result.Success();
    }

    /// <summary>
    /// Puts the project's deliverables in a new order, on behalf of an actor who must be authorized to manage
    /// it. <paramref name="orderedIds"/> names every deliverable exactly once. Needs <see cref="Deliverables"/>
    /// loaded.
    /// </summary>
    public Result ReorderDeliverables(PpmActor actor, ProjectAncestryRoles ancestry, IReadOnlyList<Guid> orderedIds, Instant timestamp)
    {
        Guard.Against.Null(orderedIds, nameof(orderedIds));

        if (!CanManageProject(actor, ancestry))
            return Result.Failure(UnauthorizedDeliverableActorError);

        if (IsClosed)
            return Result.Failure(ClosedProjectDeliverablesError);

        if (orderedIds.Count != _deliverables.Count
            || orderedIds.Distinct().Count() != orderedIds.Count
            || orderedIds.Any(id => _deliverables.All(d => d.Id != id)))
        {
            return Result.Failure("The new order must name each of the project's deliverables exactly once.");
        }

        Guid[] previousOrder = [.. _deliverables.OrderBy(d => d.Order).Select(d => d.Id)];
        if (previousOrder.SequenceEqual(orderedIds))
            return Result.Success();

        for (var i = 0; i < orderedIds.Count; i++)
        {
            _deliverables.Single(d => d.Id == orderedIds[i]).SetOrder(i + 1);
        }

        Raise(new ProjectDeliverablesReorderedEvent(Id, Key, previousOrder, [.. orderedIds], actor.ToEventActor(), timestamp));

        return Result.Success();
    }

    /// <summary>
    /// Deletes a deliverable, on behalf of an actor who must be authorized to manage the project. Allowed only
    /// before work on the project begins — while it is Proposed or Approved — and while the deliverable is still
    /// in a Proposed status. Later, a deliverable is descoped instead, which keeps it and why. Needs that
    /// deliverable loaded with its <see cref="ProjectDeliverable.TaskLinks"/>: the database does not cascade from a
    /// deliverable to its links, so an unloaded link fails the save.
    /// </summary>
    public Result RemoveDeliverable(PpmActor actor, ProjectAncestryRoles ancestry, Guid deliverableId, Instant timestamp)
    {
        var found = ManageableDeliverable(actor, ancestry, deliverableId);
        if (found.IsFailure)
            return found;

        var deliverable = found.Value;

        if (Status is not (ProjectStatus.Proposed or ProjectStatus.Approved) || deliverable.StatusCategory != StatusCategory.Proposed)
            return Result.Failure("Only a deliverable not yet started, on a project not yet started, can be deleted. Descope it instead.");

        foreach (var link in deliverable.TaskLinks.ToList())
            Unlink(link, deliverable, _tasks.FirstOrDefault(t => t.Id == link.ProjectTaskId));

        _deliverables.Remove(deliverable);

        Raise(new ProjectDeliverableRemovedEvent(Id, Key, deliverable.Id, deliverable.Name, actor.ToEventActor(), timestamp));

        return Result.Success();
    }

    /// <summary>
    /// Refuses a deliverable name the project already uses, ignoring case and surrounding whitespace. Every
    /// deliverable counts, descoped ones too: a name is how people tell them apart, and how an import finds one.
    /// </summary>
    /// <param name="exceptId">The deliverable being renamed, which may keep its own name.</param>
    private Result CheckDeliverableNameIsFree(string? name, Guid? exceptId)
    {
        var trimmed = name?.Trim();
        if (string.IsNullOrEmpty(trimmed))
            return Result.Success();

        return _deliverables.Any(d => d.Id != exceptId && string.Equals(d.Name, trimmed, StringComparison.OrdinalIgnoreCase))
            ? Result.Failure($"Project {Key} already has a deliverable named '{trimmed}'.")
            : Result.Success();
    }

    /// <summary>
    /// The loaded deliverable an actor may change: they manage the project, and the project is still open.
    /// </summary>
    private Result<ProjectDeliverable> ManageableDeliverable(PpmActor actor, ProjectAncestryRoles ancestry, Guid deliverableId)
    {
        if (!CanManageProject(actor, ancestry))
            return Result.Failure<ProjectDeliverable>(UnauthorizedDeliverableActorError);

        if (IsClosed)
            return Result.Failure<ProjectDeliverable>(ClosedProjectDeliverablesError);

        var deliverable = _deliverables.FirstOrDefault(d => d.Id == deliverableId);
        return deliverable is null
            ? Result.Failure<ProjectDeliverable>($"Deliverable {deliverableId} not found on project {Key}.")
            : deliverable;
    }

    #endregion Deliverables

    #region Deliverable Links

    /// <summary>
    /// Sets which plan tasks serve a deliverable, replacing its links: a task not named is unlinked. Changing the
    /// links takes the same delivery leadership as the deliverable itself; it raises no event and leaves
    /// <see cref="Revision"/> alone.
    /// </summary>
    /// <remarks>
    /// Needs that deliverable loaded with its <see cref="ProjectDeliverable.TaskLinks"/>, and every named task
    /// loaded. A task the project has not loaded is refused as not found, which is also what keeps links within
    /// one project. Naming the links it already has changes nothing and needs no leadership.
    /// </remarks>
    /// <param name="actor">The acting employee and their administrator standing.</param>
    /// <param name="ancestry">Role assignments on the parent portfolio and program.</param>
    /// <param name="deliverableId">The deliverable whose links are replaced.</param>
    /// <param name="taskIds">Every task that should serve the deliverable; empty unlinks them all.</param>
    public Result SetDeliverableTasks(PpmActor actor, ProjectAncestryRoles ancestry, Guid deliverableId, IReadOnlyCollection<Guid> taskIds)
    {
        Guard.Against.Null(taskIds, nameof(taskIds));

        var deliverable = _deliverables.FirstOrDefault(d => d.Id == deliverableId);
        if (deliverable is null)
            return Result.Failure($"Deliverable {deliverableId} not found on project {Key}.");

        var tasksById = _tasks.ToDictionary(t => t.Id);
        var wanted = taskIds.ToHashSet();
        var missing = wanted.Where(id => !tasksById.ContainsKey(id)).ToList();
        if (missing.Count > 0)
            return Result.Failure($"Tasks not found on project {Key}: {string.Join(", ", missing)}.");

        if (wanted.SetEquals(deliverable.TaskLinks.Select(l => l.ProjectTaskId)))
            return Result.Success();

        if (!CanManageProject(actor, ancestry))
            return Result.Failure(UnauthorizedDeliverableActorError);

        foreach (var link in deliverable.TaskLinks.Where(l => !wanted.Contains(l.ProjectTaskId)).ToList())
            Unlink(link, deliverable, tasksById.GetValueOrDefault(link.ProjectTaskId));

        var linked = deliverable.TaskLinks.Select(l => l.ProjectTaskId).ToHashSet();
        foreach (var taskId in wanted.Where(id => !linked.Contains(id)))
            Link(deliverable, tasksById[taskId]);

        return Result.Success();
    }

    /// <summary>
    /// Sets which deliverables a plan task serves, replacing its links: a deliverable not named is unlinked.
    /// Changing the links takes the same delivery leadership as the deliverables themselves; it raises no event and
    /// leaves <see cref="Revision"/> alone.
    /// </summary>
    /// <remarks>
    /// Needs that task loaded with its <see cref="ProjectTask.DeliverableLinks"/>, and every named deliverable
    /// loaded. A deliverable the project has not loaded is refused as not found, which is also what keeps links
    /// within one project. Naming the links it already has changes nothing and needs no leadership, so an edit to
    /// the task that sends its links back unchanged is not refused for them.
    /// </remarks>
    /// <param name="actor">The acting employee and their administrator standing.</param>
    /// <param name="ancestry">Role assignments on the parent portfolio and program.</param>
    /// <param name="taskId">The task whose links are replaced.</param>
    /// <param name="deliverableIds">Every deliverable the task should serve; empty unlinks them all.</param>
    public Result SetTaskDeliverables(PpmActor actor, ProjectAncestryRoles ancestry, Guid taskId, IReadOnlyCollection<Guid> deliverableIds)
    {
        Guard.Against.Null(deliverableIds, nameof(deliverableIds));

        var task = _tasks.FirstOrDefault(t => t.Id == taskId);
        if (task is null)
            return Result.Failure($"Task {taskId} not found on project {Key}.");

        var deliverablesById = _deliverables.ToDictionary(d => d.Id);
        var wanted = deliverableIds.ToHashSet();
        var missing = wanted.Where(id => !deliverablesById.ContainsKey(id)).ToList();
        if (missing.Count > 0)
            return Result.Failure($"Deliverables not found on project {Key}: {string.Join(", ", missing)}.");

        if (wanted.SetEquals(task.DeliverableLinks.Select(l => l.ProjectDeliverableId)))
            return Result.Success();

        if (!CanManageProject(actor, ancestry))
            return Result.Failure(UnauthorizedDeliverableActorError);

        foreach (var link in task.DeliverableLinks.Where(l => !wanted.Contains(l.ProjectDeliverableId)).ToList())
            Unlink(link, deliverablesById.GetValueOrDefault(link.ProjectDeliverableId), task);

        var linked = task.DeliverableLinks.Select(l => l.ProjectDeliverableId).ToHashSet();
        foreach (var deliverableId in wanted.Where(id => !linked.Contains(id)))
            Link(deliverablesById[deliverableId], task);

        return Result.Success();
    }

    private static void Link(ProjectDeliverable deliverable, ProjectTask task)
    {
        var link = ProjectDeliverableTask.Create(deliverable.Id, task.Id);
        deliverable.AddTaskLink(link);
        task.AddDeliverableLink(link);
    }

    /// <summary>Removes a link from whichever of its two ends are loaded.</summary>
    private static void Unlink(ProjectDeliverableTask link, ProjectDeliverable? deliverable, ProjectTask? task)
    {
        deliverable?.RemoveTaskLink(link);
        task?.RemoveDeliverableLink(link);
    }

    #endregion Deliverable Links

    /// <summary>
    /// Raises a change to the project record or its deliverables, advancing <see cref="Revision"/> with it.
    /// </summary>
    /// <remarks>
    /// Every such change raises an event, so tying the two together means no change can forget the revision.
    /// Creation events are added directly instead: they wait for the first save, and a new project starts at
    /// revision 0.
    /// </remarks>
    private void Raise(DomainEvent domainEvent)
    {
        Revision++;
        AddDomainEvent(domainEvent);
    }

    /// <summary>
    /// Creates a new project.
    /// </summary>
    /// <param name="name"></param>
    /// <param name="description"></param>
    /// <param name="key"></param>
    /// <param name="expenditureCategoryId"></param>
    /// <param name="dateRange"></param>
    /// <param name="portfolioId"></param>
    /// <param name="programId"></param>
    /// <param name="roles"></param>
    /// <param name="strategicThemes"></param>
    /// <param name="timestamp"></param>
    internal static Project Create(string name, string description, ProjectKey key, int expenditureCategoryId, LocalDateRange? dateRange, Guid portfolioId, double rank, Guid? programId, string? businessCase, string? expectedBenefits, Dictionary<ProjectRole, HashSet<Guid>>? roles, HashSet<Guid>? strategicThemes, Instant timestamp, PpmActor actor)
    {
        var project = new Project(name, description, key, ProjectStatus.Proposed, expenditureCategoryId, dateRange, portfolioId, rank, programId, businessCase, expectedBenefits, roles, strategicThemes);

        var originEntry = new ProjectStatusHistory(
            project.Id,
            fromStatus: null,
            ProjectStatus.Proposed,
            actor.UserId,
            actor.EmployeeIdOrNull,
            timestamp,
            ProjectStatusHistorySource.Recorded,
            reason: null,
            sequence: 1);

        project._statusHistory.Add(originEntry);

        // The origin row is written here rather than through ChangeStatus, so the count is set to match
        // it explicitly.
        project.StatusTransitionCount = 1;

        // Built now, not when the action runs: the event records the project as created, and an import
        // walks it to a later status before the first save. Every value is known here, Key included.
        var created = new ProjectCreatedEvent
        (
            project,
            project.ExpenditureCategoryId,
            (int)project.Status,
            project.DateRange,
            project.PortfolioId,
            project.ProgramId,
            project.BusinessCase,
            project.ExpectedBenefits,
            project.RoleMap(),
            [.. project.ThemeIds().Order()],
            actor.ToEventActor(),
            timestamp
        );
        project.AddPostPersistenceAction(() => project.AddDomainEvent(created));

        // Raised here rather than by ChangeStatus, which the origin row deliberately bypasses. Without
        // it a created project would record no transition while an existing one has its origin row
        // replayed into the log, so the two would disagree about how a project's history starts.
        // Post-persistence so it follows the created event rather than preceding it.
        project.AddPostPersistenceAction(() => project.AddDomainEvent(
            new ProjectStatusChangedEventV2(
                originEntry.Id,
                project.Id,
                project.Key,
                fromStatus: null,
                fromCategory: null,
                ProjectStatus.Proposed.ToString(),
                ProjectStatusLifecycle.CategoryOf(ProjectStatus.Proposed),
                isBackward: false,
                reason: null,
                originEntry.Sequence,
                actor.ToEventActor(),
                timestamp)));

        return project;
    }
}
