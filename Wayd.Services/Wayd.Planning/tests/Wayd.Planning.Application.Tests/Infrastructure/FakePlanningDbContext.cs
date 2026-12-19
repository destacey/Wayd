using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Wayd.Common.Application.Persistence;
using Wayd.Common.Domain.AppIntegrations;
using Wayd.Common.Domain.Employees;
using Wayd.Common.Domain.Identity;
using Wayd.Common.Domain.Scoring;
using Wayd.Planning.Application.Persistence;
using Wayd.Planning.Domain.Models;
using Wayd.Planning.Domain.Models.PlanningPoker;
using Wayd.Planning.Domain.Models.Roadmaps;
using Wayd.Planning.Domain.Models.StoryMaps;
using Wayd.Tests.Shared.Infrastructure;

namespace Wayd.Planning.Application.Tests.Infrastructure;

/// <summary>
/// A test double for IPlanningDbContext that provides in-memory collections for all DbSets.
/// This eliminates the need for complex Moq setups in tests and is reusable across all Planning domain tests.
/// </summary>
public class FakePlanningDbContext : IPlanningDbContext, IDisposable
{
    // Planning domain entities
    private readonly List<PlanningIntervalObjective> _planningIntervalObjectives = [];
    private readonly List<PlanningInterval> _planningIntervals = [];
    private readonly List<PlanningIntervalIterationSprint> _planningIntervalIterationSprints = [];
    private readonly List<Risk> _risks = [];
    private readonly List<PlanningSprint> _planningSprints = [];
    private readonly List<PlanningTeam> _planningTeams = [];
    private readonly List<PlanningIntervalObjectiveHealthCheck> _planningIntervalObjectiveHealthChecks = [];
    private readonly List<Roadmap> _roadmaps = [];
    private readonly List<EstimationScale> _estimationScales = [];
    private readonly List<PokerSession> _pokerSessions = [];
    private readonly List<StoryMap> _storyMaps = [];

    // Common domain entities
    private readonly List<Employee> _employees = [];
    private readonly List<ExternalEmployeeBlacklistItem> _externalEmployeeBlacklistItems = [];
    private readonly List<ExternalIdentityMapping> _externalIdentityMappings = [];
    private readonly List<OidcProvider> _oidcProviders = [];
    private readonly List<PersonalAccessToken> _personalAccessTokens = [];
    private readonly List<User> _waydUsers = [];
    private readonly List<ScoringModelFamily> _scoringModelFamilies = [];
    private readonly List<ScoringModel> _scoringModels = [];

    public DbSet<PlanningIntervalObjective> PlanningIntervalObjectives => _planningIntervalObjectives.AsDbSet();
    public DbSet<PlanningInterval> PlanningIntervals => _planningIntervals.AsDbSet();
    public DbSet<PlanningIntervalIterationSprint> PlanningIntervalIterationSprints => _planningIntervalIterationSprints.AsDbSet();
    public DbSet<Risk> Risks => _risks.AsDbSet();
    public DbSet<PlanningSprint> PlanningSprints => _planningSprints.AsDbSet();
    public DbSet<PlanningTeam> PlanningTeams => _planningTeams.AsDbSet();
    public DbSet<PlanningIntervalObjectiveHealthCheck> PlanningIntervalObjectiveHealthChecks => _planningIntervalObjectiveHealthChecks.AsDbSet();
    public DbSet<Roadmap> Roadmaps => _roadmaps.AsDbSet();
    public DbSet<EstimationScale> EstimationScales => _estimationScales.AsDbSet();
    public DbSet<EstimationScaleVersion> EstimationScaleVersions => _estimationScales.SelectMany(s => s.Versions).ToList().AsDbSet();
    public DbSet<PokerSession> PokerSessions => _pokerSessions.AsDbSet();
    public DbSet<StoryMap> StoryMaps => _storyMaps.AsDbSet();
    public DbSet<Employee> Employees => _employees.AsDbSet();
    public DbSet<ExternalEmployeeBlacklistItem> ExternalEmployeeBlacklistItems => _externalEmployeeBlacklistItems.AsDbSet();
    public DbSet<ExternalIdentityMapping> ExternalIdentityMappings => _externalIdentityMappings.AsDbSet();
    public DbSet<OidcProvider> OidcProviders => _oidcProviders.AsDbSet();
    public DbSet<PersonalAccessToken> PersonalAccessTokens => _personalAccessTokens.AsDbSet();
    public DbSet<User> WaydUsers => _waydUsers.AsDbSet();
    public DbSet<ScoringModelFamily> ScoringModelFamilies => _scoringModelFamilies.AsDbSet();
    public DbSet<ScoringModel> ScoringModels => _scoringModels.AsDbSet();

    // Null: a fake cannot build a real ChangeTracker, so code under test must tolerate its absence.
    public ChangeTracker ChangeTracker => null!;

    public DatabaseFacade Database => throw new NotImplementedException("Database operations are not supported in FakePlanningDbContext. Use integration tests with a real DbContext for database-specific functionality.");

    /// <summary>
    /// How many times SaveChangesAsync has been called, including calls that threw.
    /// </summary>
    public int SaveChangesCallCount { get; private set; }

    /// <summary>
    /// Number of upcoming SaveChanges calls that should fail with a concurrency conflict, for
    /// exercising retry-on-conflict paths. Each throw consumes one.
    /// </summary>
    public int ConcurrencyConflictsToThrow { get; set; }

    /// <summary>
    /// An exception the next save throws instead of saving, as a real context does on a unique-index collision.
    /// Cleared once thrown.
    /// </summary>
    public Exception? FailNextSaveWith { get; set; }

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        SaveChangesCallCount++;

        if (FailNextSaveWith is { } failure)
        {
            FailNextSaveWith = null;
            throw failure;
        }

        if (ConcurrencyConflictsToThrow > 0)
        {
            ConcurrencyConflictsToThrow--;
            throw new DbUpdateConcurrencyException("Simulated concurrency conflict.");
        }

        // Return the total number of entities as a simple success indicator
        var count = _planningSprints.Count + _planningIntervals.Count + _risks.Count +
                    _planningTeams.Count + _planningIntervalObjectiveHealthChecks.Count + _roadmaps.Count +
                    _estimationScales.Count + _pokerSessions.Count +
                    _employees.Count + _externalEmployeeBlacklistItems.Count + _externalIdentityMappings.Count + _personalAccessTokens.Count;
        return Task.FromResult(count);
    }

    /// <summary>
    /// The number of units of work committed. The fake takes no locks and opens no transaction, so a save inside a
    /// unit of work stands whether or not it is committed.
    /// </summary>
    public int UnitOfWorkCommitCount { get; private set; }

    /// <summary>
    /// Begins a unit of work that counts its commit and locks nothing; the ordering the lock gives is covered by the
    /// SQL Server integration tests.
    /// </summary>
    public Task<IUnitOfWork> BeginPokerRoundVoting(Guid sessionId, Guid? roundId, CancellationToken cancellationToken) =>
        Task.FromResult<IUnitOfWork>(new FakeUnitOfWork(this));

    /// <summary>
    /// Begins a unit of work that counts its commit and locks nothing; the ordering the lock gives is covered by the
    /// SQL Server integration tests.
    /// </summary>
    public Task<IUnitOfWork> BeginExclusivePokerRoundChange(Guid sessionId, Guid? roundId, CancellationToken cancellationToken) =>
        Task.FromResult<IUnitOfWork>(new FakeUnitOfWork(this));

    private sealed class FakeUnitOfWork(FakePlanningDbContext context) : IUnitOfWork
    {
        public Task CommitAsync(CancellationToken cancellationToken)
        {
            context.UnitOfWorkCommitCount++;
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    public EntityEntry<TEntity> Entry<TEntity>(TEntity entity) where TEntity : class
    {
        throw new NotImplementedException("Entry tracking is not needed for unit tests. If you need this, consider using integration tests with a real DbContext.");
    }

    public EntityEntry Entry(object entity)
    {
        throw new NotImplementedException("Entry tracking is not needed for unit tests. If you need this, consider using integration tests with a real DbContext.");
    }

    #region Helper Methods for Test Setup

    // PlanningInterval
    public void AddPlanningInterval(PlanningInterval planningInterval) => _planningIntervals.Add(planningInterval);
    public void AddPlanningIntervals(IEnumerable<PlanningInterval> planningIntervals) => _planningIntervals.AddRange(planningIntervals);

    // PlanningIntervalObjective
    public void AddPlanningIntervalObjective(PlanningIntervalObjective objective) => _planningIntervalObjectives.Add(objective);
    public void AddPlanningIntervalObjectives(IEnumerable<PlanningIntervalObjective> objectives) => _planningIntervalObjectives.AddRange(objectives);

    // Risk
    public void AddRisk(Risk risk) => _risks.Add(risk);
    public void AddRisks(IEnumerable<Risk> risks) => _risks.AddRange(risks);

    // PlanningSprint
    public void AddPlanningSprint(PlanningSprint planningSprint) => _planningSprints.Add(planningSprint);
    public void AddPlanningSprints(IEnumerable<PlanningSprint> planningSprints) => _planningSprints.AddRange(planningSprints);

    // PlanningIntervalIterationSprint and PlanningTeam
    public void AddPlanningIntervalIterationSprints(IEnumerable<PlanningIntervalIterationSprint> mappings) => _planningIntervalIterationSprints.AddRange(mappings);
    public void AddPlanningTeam(PlanningTeam planningTeam) => _planningTeams.Add(planningTeam);
    public void AddPlanningTeams(IEnumerable<PlanningTeam> planningTeams) => _planningTeams.AddRange(planningTeams);

    // PlanningIntervalObjectiveHealthCheck
    public void AddPlanningIntervalObjectiveHealthCheck(PlanningIntervalObjectiveHealthCheck healthCheck) => _planningIntervalObjectiveHealthChecks.Add(healthCheck);
    public void AddPlanningIntervalObjectiveHealthChecks(IEnumerable<PlanningIntervalObjectiveHealthCheck> healthChecks) => _planningIntervalObjectiveHealthChecks.AddRange(healthChecks);

    // Roadmap
    public void AddRoadmap(Roadmap roadmap) => _roadmaps.Add(roadmap);
    public void AddRoadmaps(IEnumerable<Roadmap> roadmaps) => _roadmaps.AddRange(roadmaps);

    // EstimationScale
    public void AddEstimationScale(EstimationScale scale) => _estimationScales.Add(scale);
    public void AddEstimationScales(IEnumerable<EstimationScale> scales) => _estimationScales.AddRange(scales);

    // PokerSession
    public void AddPokerSession(PokerSession session) => _pokerSessions.Add(session);
    public void AddPokerSessions(IEnumerable<PokerSession> sessions) => _pokerSessions.AddRange(sessions);

    // StoryMap
    public void AddStoryMap(StoryMap storyMap) => _storyMaps.Add(storyMap);
    public void AddStoryMaps(IEnumerable<StoryMap> storyMaps) => _storyMaps.AddRange(storyMaps);

    // Employee
    public void AddEmployee(Employee employee) => _employees.Add(employee);
    public void AddEmployees(IEnumerable<Employee> employees) => _employees.AddRange(employees);

    // User (WaydUsers)
    public void AddUser(User user) => _waydUsers.Add(user);
    public void AddUsers(IEnumerable<User> users) => _waydUsers.AddRange(users);

    /// <summary>
    /// Clears all entities from the fake context and resets counters.
    /// Useful for test cleanup or test isolation.
    /// </summary>
    public void Clear()
    {
        _planningSprints.Clear();
        _planningIntervals.Clear();
        _planningIntervalObjectives.Clear();
        _risks.Clear();
        _planningTeams.Clear();
        _planningIntervalObjectiveHealthChecks.Clear();
        _roadmaps.Clear();
        _estimationScales.Clear();
        _pokerSessions.Clear();
        _storyMaps.Clear();
        _employees.Clear();
        _waydUsers.Clear();
        _externalEmployeeBlacklistItems.Clear();
        _externalIdentityMappings.Clear();
        _personalAccessTokens.Clear();
        SaveChangesCallCount = 0;
    }

    /// <summary>
    /// Disposes the fake context by clearing all data.
    /// </summary>
    public void Dispose()
    {
        Clear();
        GC.SuppressFinalize(this);
    }

    #endregion
}
