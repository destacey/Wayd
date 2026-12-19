using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Wayd.Common.Application.Persistence;
using Wayd.Common.Domain.AppIntegrations;
using Wayd.Common.Domain.Enums.Work;
using Wayd.Common.Domain.Employees;
using Wayd.Common.Domain.Identity;
using Wayd.Common.Domain.Scoring;
using Wayd.Tests.Shared.Infrastructure;
using Wayd.Work.Application.Persistence;
using Wayd.Work.Domain.Models;

namespace Wayd.Work.Application.Tests.Infrastructure;

/// <summary>
/// A test double for IWorkDbContext that provides in-memory collections for all DbSets.
/// This eliminates the need for complex Moq setups in tests and is reusable across all Work domain tests.
/// </summary>
public class FakeWorkDbContext : IWorkDbContext, IDisposable
{
    // Work domain entities
    private readonly List<Workspace> _workspaces = [];
    private readonly List<WorkProcess> _workProcesses = [];
    private readonly List<WorkItem> _workItems = [];
    private readonly List<WorkType> _workTypes = [];
    private readonly List<LegacyWorkStatusDescription> _legacyWorkStatusDescriptions = [];
    private readonly List<WorkTypeHierarchy> _workTypeHierarchies = [];
    private readonly List<WorkTeam> _workTeams = [];
    private readonly List<WorkProject> _workProjects = [];
    private readonly List<WorkExternalSystem> _workExternalSystems = [];
    private readonly List<Iteration> _iterations = [];
    private readonly List<WorkItemReference> _workItemReferences = [];
    private readonly List<WorkItemHierarchy> _workItemHierarchies = [];
    private readonly List<WorkItemDependency> _workItemDependencies = [];
    private readonly List<WorkItemStateHistory> _workItemStateHistory = [];
    private readonly List<WorkItemSourceRevision> _workItemSourceRevisions = [];
    private readonly List<WorkItemRevisionFill> _workItemRevisionFills = [];

    // Common domain entities
    private readonly List<Employee> _employees = [];
    private readonly List<ExternalEmployeeBlacklistItem> _externalEmployeeBlacklistItems = [];
    private readonly List<ExternalIdentityMapping> _externalIdentityMappings = [];
    private readonly List<OidcProvider> _oidcProviders = [];
    private readonly List<PersonalAccessToken> _personalAccessTokens = [];
    private readonly List<User> _waydUsers = [];
    private readonly List<ScoringModelFamily> _scoringModelFamilies = [];
    private readonly List<ScoringModel> _scoringModels = [];

    // DbSet properties
    public DbSet<Workspace> Workspaces => _workspaces.AsDbSet();
    public DbSet<WorkProcess> WorkProcesses => _workProcesses.AsDbSet();
    public DbSet<WorkItem> WorkItems => _workItems.AsDbSet();
    public DbSet<WorkType> WorkTypes => _workTypes.AsDbSet();
    public DbSet<LegacyWorkStatusDescription> LegacyWorkStatusDescriptions => _legacyWorkStatusDescriptions.AsDbSet();
    public DbSet<WorkTypeHierarchy> WorkTypeHierarchies => _workTypeHierarchies.AsDbSet();
    public DbSet<WorkTeam> WorkTeams => _workTeams.AsDbSet();
    public DbSet<WorkProject> WorkProjects => _workProjects.AsDbSet();
    public DbSet<WorkExternalSystem> WorkExternalSystems => _workExternalSystems.AsDbSet();
    public DbSet<Iteration> Iterations => _iterations.AsDbSet();
    public DbSet<WorkItemReference> WorkItemReferences => _workItemReferences.AsDbSet();
    public DbSet<WorkItemHierarchy> WorkItemHierarchies => _workItemHierarchies.AsDbSet();
    public DbSet<WorkItemDependency> WorkItemDependencies => _workItemDependencies.AsDbSet();
    public DbSet<WorkItemStateHistory> WorkItemStateHistory => _workItemStateHistory.AsDbSet();
    public DbSet<WorkItemSourceRevision> WorkItemSourceRevisions => _workItemSourceRevisions.AsDbSet();
    public DbSet<WorkItemRevisionFill> WorkItemRevisionFills => _workItemRevisionFills.AsDbSet();
    public DbSet<Employee> Employees => _employees.AsDbSet();
    public DbSet<ExternalEmployeeBlacklistItem> ExternalEmployeeBlacklistItems => _externalEmployeeBlacklistItems.AsDbSet();
    public DbSet<ExternalIdentityMapping> ExternalIdentityMappings => _externalIdentityMappings.AsDbSet();
    public DbSet<OidcProvider> OidcProviders => _oidcProviders.AsDbSet();
    public DbSet<PersonalAccessToken> PersonalAccessTokens => _personalAccessTokens.AsDbSet();
    public DbSet<User> WaydUsers => _waydUsers.AsDbSet();
    public DbSet<ScoringModelFamily> ScoringModelFamilies => _scoringModelFamilies.AsDbSet();
    public DbSet<ScoringModel> ScoringModels => _scoringModels.AsDbSet();

    // No real tracker can be built without a provider, so this is null; handlers null-check it (ChangeTracker?.Clear()).
    public ChangeTracker ChangeTracker => null!;

    public DatabaseFacade Database => throw new NotImplementedException("Database operations are not supported in FakeWorkDbContext. Use integration tests with a real DbContext for database-specific functionality.");

    public IQueryable<WorkItem> SearchWorkItems(string searchTerm, WorkTypeTier? tier, int top) =>
        new TestAsyncEnumerable<WorkItem>(
            _workItems
                .Where(e => e.Title.Contains(searchTerm, StringComparison.OrdinalIgnoreCase)
                    || ((string)e.Key).Contains(searchTerm, StringComparison.OrdinalIgnoreCase)
                    || (e.ParentId.HasValue && ((string)e.Parent!.Key).Contains(searchTerm, StringComparison.OrdinalIgnoreCase)))
                .Where(e => tier is null || e.Type.Level!.Tier == tier)
                // Mirror the real context's ordering (by the KeyPrefix/KeyNumber computed columns)
                // so Take(top) selects the same subset when matches exceed the limit.
                .OrderBy(e => e.Key.WorkspaceKey)
                .ThenBy(e => e.Key.WorkItemNumber)
                .Take(top));

    /// <summary>
    /// The number of units of work committed. In-memory saves have no transaction, so the scope only records
    /// that the handler committed it.
    /// </summary>
    public int UnitOfWorkCommitCount { get; private set; }

    public IDisposable WithCommandTimeout(TimeSpan timeout) => new NoTimeoutChange();

    private sealed class NoTimeoutChange : IDisposable
    {
        public void Dispose() { }
    }

    public Task<IUnitOfWork> BeginUnitOfWork(CancellationToken cancellationToken) =>
        Task.FromResult<IUnitOfWork>(new FakeUnitOfWork(this));

    private sealed class FakeUnitOfWork(FakeWorkDbContext context) : IUnitOfWork
    {
        public Task CommitAsync(CancellationToken cancellationToken)
        {
            context.UnitOfWorkCommitCount++;
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    /// <summary>
    /// Gets the number of times SaveChangesAsync has been called.
    /// Useful for asserting that the handler saved changes at the expected times.
    /// </summary>
    public int SaveChangesCallCount { get; private set; }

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

        // Return the total number of entities as a simple success indicator
        var count = _workspaces.Count + _workProcesses.Count + _workItems.Count +
                    _workTypes.Count + _legacyWorkStatusDescriptions.Count +
                    _workTypeHierarchies.Count + _workTeams.Count + _workProjects.Count +
                    _iterations.Count + _employees.Count + _externalEmployeeBlacklistItems.Count + _externalIdentityMappings.Count +
                    _personalAccessTokens.Count;
        return Task.FromResult(count);
    }

    public EntityEntry<TEntity> Entry<TEntity>(TEntity entity) where TEntity : class
    {
        // For unit tests, entity tracking is typically not needed
        // If you need this for specific tests, consider using integration tests with a real DbContext
        throw new NotImplementedException("Entry tracking is not needed for unit tests. If you need this, consider using integration tests with a real DbContext.");
    }

    public EntityEntry Entry(object entity)
    {
        // For unit tests, entity tracking is typically not needed
        throw new NotImplementedException("Entry tracking is not needed for unit tests. If you need this, consider using integration tests with a real DbContext.");
    }

    #region Helper Methods for Test Setup

    // Workspace
    public void AddWorkspace(Workspace workspace) => _workspaces.Add(workspace);
    public void AddWorkspaces(IEnumerable<Workspace> workspaces) => _workspaces.AddRange(workspaces);

    // WorkProcess
    public void AddWorkProcess(WorkProcess workProcess) => _workProcesses.Add(workProcess);
    public void AddWorkProcesses(IEnumerable<WorkProcess> workProcesses) => _workProcesses.AddRange(workProcesses);

    // WorkItem
    public void AddWorkItem(WorkItem workItem) => _workItems.Add(workItem);
    public void AddWorkItems(IEnumerable<WorkItem> workItems) => _workItems.AddRange(workItems);

    // WorkType
    public void AddWorkType(WorkType workType) => _workTypes.Add(workType);
    public void AddWorkTypes(IEnumerable<WorkType> workTypes) => _workTypes.AddRange(workTypes);

    // LegacyWorkStatusDescription
    public void AddLegacyWorkStatusDescription(LegacyWorkStatusDescription description) => _legacyWorkStatusDescriptions.Add(description);

    // WorkTypeHierarchy
    public void AddWorkTypeHierarchy(WorkTypeHierarchy hierarchy) => _workTypeHierarchies.Add(hierarchy);
    public void AddWorkTypeHierarchies(IEnumerable<WorkTypeHierarchy> hierarchies) => _workTypeHierarchies.AddRange(hierarchies);

    // WorkTeam
    public void AddWorkTeam(WorkTeam team) => _workTeams.Add(team);
    public void AddWorkTeams(IEnumerable<WorkTeam> teams) => _workTeams.AddRange(teams);

    // WorkExternalSystem
    public void AddWorkExternalSystem(WorkExternalSystem system) => _workExternalSystems.Add(system);

    // WorkProject
    public void AddWorkProject(WorkProject project) => _workProjects.Add(project);
    public void AddWorkProjects(IEnumerable<WorkProject> projects) => _workProjects.AddRange(projects);

    // Iteration
    public void AddIteration(Iteration iteration) => _iterations.Add(iteration);
    public void AddIterations(IEnumerable<Iteration> iterations) => _iterations.AddRange(iterations);

    // WorkItemReference
    public void AddWorkItemReference(WorkItemReference reference) => _workItemReferences.Add(reference);

    // WorkItemDependency
    public void AddWorkItemDependency(WorkItemDependency dependency) => _workItemDependencies.Add(dependency);
    public void AddWorkItemDependencies(IEnumerable<WorkItemDependency> dependencies) => _workItemDependencies.AddRange(dependencies);

    // Employee
    public void AddEmployee(Employee employee) => _employees.Add(employee);
    public void AddEmployees(IEnumerable<Employee> employees) => _employees.AddRange(employees);

    /// <summary>
    /// Clears all entities from the fake context and resets counters.
    /// Useful for test cleanup or test isolation.
    /// </summary>
    public void Clear()
    {
        _workspaces.Clear();
        _workProcesses.Clear();
        _workItems.Clear();
        _workTypes.Clear();
        _legacyWorkStatusDescriptions.Clear();
        _workTypeHierarchies.Clear();
        _workTeams.Clear();
        _workProjects.Clear();
        _iterations.Clear();
        _workItemReferences.Clear();
        _workItemHierarchies.Clear();
        _workItemDependencies.Clear();
        _workItemStateHistory.Clear();
        _employees.Clear();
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
