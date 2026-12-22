using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Wayd.Common.Application.Persistence;
using Wayd.Common.Domain.AppIntegrations;
using Wayd.Common.Domain.Employees;
using Wayd.Common.Domain.Identity;
using Wayd.Common.Domain.Scoring;
using Wayd.ProjectPortfolioManagement.Domain.Models;
using Wayd.ProjectPortfolioManagement.Domain.Models.Scoring;
using Wayd.ProjectPortfolioManagement.Domain.Models.StrategicInitiatives;
using Wayd.Tests.Shared.Infrastructure;

namespace Wayd.ProjectPortfolioManagement.Application.Tests.Infrastructure;

/// <summary>
/// An in-memory IProjectPortfolioManagementDbContext for handler tests: each DbSet reads a list the test seeds
/// through the Add helpers. LINQ runs as LINQ-to-Objects, so <c>.Include</c> is a no-op here.
/// </summary>
public class FakeProjectPortfolioManagementDbContext : IProjectPortfolioManagementDbContext, IDisposable
{
    // ProjectPortfolioManagement domain entities
    private readonly List<ExpenditureCategory> _expenditureCategories = [];
    private readonly List<ProjectPortfolio> _portfolios = [];
    private readonly List<Program> _programs = [];
    private readonly List<Project> _projects = [];
    private readonly List<ProjectHealthCheck> _projectHealthChecks = [];
    private readonly List<ProjectScore> _projectScores = [];
    private readonly List<ProjectStatusHistory> _projectStatusHistory = [];
    private readonly List<ProjectTask> _projectTasks = [];
    private readonly List<ProjectTaskDependency> _projectTaskDependencies = [];
    private readonly List<PpmTeam> _ppmTeams = [];
    private readonly List<StrategicTheme> _ppmStrategicThemes = [];
    private readonly List<StrategicInitiative> _strategicInitiatives = [];
    private readonly List<ProjectLifecycle> _projectLifecycles = [];
    private readonly List<ProjectStage> _projectStages = [];
    private readonly List<ScoringModelFamily> _scoringModelFamilies = [];
    private readonly List<ScoringModel> _scoringModels = [];

    // Common domain entities
    private readonly List<Employee> _employees = [];
    private readonly List<ExternalEmployeeBlacklistItem> _externalEmployeeBlacklistItems = [];
    private readonly List<ExternalIdentityMapping> _externalIdentityMappings = [];
    private readonly List<OidcProvider> _oidcProviders = [];
    private readonly List<PersonalAccessToken> _personalAccessTokens = [];
    private readonly List<User> _waydUsers = [];

    public DbSet<ExpenditureCategory> ExpenditureCategories => _expenditureCategories.AsDbSet();
    public DbSet<ProjectPortfolio> Portfolios => _portfolios.AsDbSet();
    public DbSet<Program> Programs => _programs.AsDbSet();
    public DbSet<Project> Projects => _projects.AsDbSet();
    public DbSet<ProjectHealthCheck> ProjectHealthChecks => _projectHealthChecks.AsDbSet();

    // Deliverables live inside their projects, as they do in the database, so the set reads them from there.
    public DbSet<ProjectDeliverable> ProjectDeliverables => _projects.SelectMany(p => p.Deliverables).ToList().AsDbSet();
    public DbSet<ProjectDeliverableTask> ProjectDeliverableTasks => _projects.SelectMany(p => p.Deliverables).SelectMany(d => d.TaskLinks).ToList().AsDbSet();
    public DbSet<ProjectScore> ProjectScores => _projectScores.AsDbSet();
    public DbSet<ProjectStatusHistory> ProjectStatusHistory => _projectStatusHistory.AsDbSet();
    public DbSet<ProjectTask> ProjectTasks => _projectTasks.AsDbSet();
    public DbSet<ProjectTaskDependency> ProjectTaskDependencies => _projectTaskDependencies.AsDbSet();
    public DbSet<PpmTeam> PpmTeams => _ppmTeams.AsDbSet();
    public DbSet<StrategicTheme> PpmStrategicThemes => _ppmStrategicThemes.AsDbSet();
    public DbSet<StrategicInitiative> StrategicInitiatives => _strategicInitiatives.AsDbSet();
    public DbSet<ProjectLifecycle> ProjectLifecycles => _projectLifecycles.AsDbSet();
    public DbSet<ProjectStage> ProjectStages => _projectStages.AsDbSet();
    public DbSet<ScoringModelFamily> ScoringModelFamilies => _scoringModelFamilies.AsDbSet();
    public DbSet<ScoringModel> ScoringModels => _scoringModels.AsDbSet();
    public DbSet<Employee> Employees => _employees.AsDbSet();
    public DbSet<ExternalEmployeeBlacklistItem> ExternalEmployeeBlacklistItems => _externalEmployeeBlacklistItems.AsDbSet();
    public DbSet<ExternalIdentityMapping> ExternalIdentityMappings => _externalIdentityMappings.AsDbSet();
    public DbSet<OidcProvider> OidcProviders => _oidcProviders.AsDbSet();
    public DbSet<PersonalAccessToken> PersonalAccessTokens => _personalAccessTokens.AsDbSet();
    public DbSet<User> WaydUsers => _waydUsers.AsDbSet();

    // No change tracker exists without a real context; code under test that reads it gets null.
    public ChangeTracker ChangeTracker => null!;

    public DatabaseFacade Database => throw new NotImplementedException("Database operations are not supported in FakeProjectPortfolioManagementDbContext. Use integration tests with a real DbContext for database-specific functionality.");

    /// <summary>
    /// How many times SaveChangesAsync was called, including a call that threw <see cref="SaveException"/>.
    /// </summary>
    public int SaveChangesCallCount { get; private set; }

    /// <summary>
    /// Thrown by the next save once set, after it is counted — as when another save changed a concurrency token
    /// first, which an in-memory fake cannot otherwise produce.
    /// </summary>
    public Exception? SaveException { get; set; }

    /// <summary>A unit of work that commits nothing: the fake saves as it goes, with no transaction to group.</summary>
    public Task<IUnitOfWork> BeginUnitOfWork(CancellationToken cancellationToken) =>
        Task.FromResult<IUnitOfWork>(new FakeUnitOfWork());

    /// <summary>Locks nothing: the fake has no concurrent writers.</summary>
    public Task LockProjectPlan(Guid projectId, CancellationToken cancellationToken) => Task.CompletedTask;

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public Task CommitAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        SaveChangesCallCount++;

        if (SaveException is { } exception)
            throw exception;

        // Not the number of rows written: a non-error count is all callers read.
        var count = _expenditureCategories.Count + _portfolios.Count + _programs.Count +
                    _projects.Count + _projectTasks.Count + _projectTaskDependencies.Count +
                    _ppmTeams.Count + _ppmStrategicThemes.Count + _strategicInitiatives.Count +
                    _employees.Count + _externalEmployeeBlacklistItems.Count + _externalIdentityMappings.Count + _personalAccessTokens.Count;
        return Task.FromResult(count);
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

    public void AddExpenditureCategory(ExpenditureCategory category) => _expenditureCategories.Add(category);
    public void AddExpenditureCategories(IEnumerable<ExpenditureCategory> categories) => _expenditureCategories.AddRange(categories);

    public void AddPortfolio(ProjectPortfolio portfolio) => _portfolios.Add(portfolio);
    public void AddPortfolios(IEnumerable<ProjectPortfolio> portfolios) => _portfolios.AddRange(portfolios);

    public void AddProgram(Program program) => _programs.Add(program);
    public void AddPrograms(IEnumerable<Program> programs) => _programs.AddRange(programs);

    public void AddProject(Project project) => _projects.Add(project);
    public void AddProjects(IEnumerable<Project> projects) => _projects.AddRange(projects);

    public void AddProjectHealthCheck(ProjectHealthCheck healthCheck) => _projectHealthChecks.Add(healthCheck);
    public void AddProjectHealthChecks(IEnumerable<ProjectHealthCheck> healthChecks) => _projectHealthChecks.AddRange(healthChecks);

    public void AddProjectScore(ProjectScore score) => _projectScores.Add(score);
    public void AddProjectScores(IEnumerable<ProjectScore> scores) => _projectScores.AddRange(scores);

    public void AddProjectStatusHistory(ProjectStatusHistory history) => _projectStatusHistory.Add(history);
    public void AddProjectStatusHistory(IEnumerable<ProjectStatusHistory> history) => _projectStatusHistory.AddRange(history);

    public void AddProjectTask(ProjectTask task) => _projectTasks.Add(task);
    public void AddProjectTasks(IEnumerable<ProjectTask> tasks) => _projectTasks.AddRange(tasks);

    public void AddProjectTaskDependency(ProjectTaskDependency dependency) => _projectTaskDependencies.Add(dependency);
    public void AddProjectTaskDependencies(IEnumerable<ProjectTaskDependency> dependencies) => _projectTaskDependencies.AddRange(dependencies);

    public void AddPpmTeam(PpmTeam team) => _ppmTeams.Add(team);
    public void AddPpmTeams(IEnumerable<PpmTeam> teams) => _ppmTeams.AddRange(teams);

    public void AddPpmStrategicTheme(StrategicTheme theme) => _ppmStrategicThemes.Add(theme);
    public void AddPpmStrategicThemes(IEnumerable<StrategicTheme> themes) => _ppmStrategicThemes.AddRange(themes);

    public void AddStrategicInitiative(StrategicInitiative initiative) => _strategicInitiatives.Add(initiative);
    public void AddStrategicInitiatives(IEnumerable<StrategicInitiative> initiatives) => _strategicInitiatives.AddRange(initiatives);

    public void AddProjectLifecycle(ProjectLifecycle lifecycle) => _projectLifecycles.Add(lifecycle);
    public void AddProjectLifecycles(IEnumerable<ProjectLifecycle> lifecycles) => _projectLifecycles.AddRange(lifecycles);

    public void AddProjectStage(ProjectStage stage) => _projectStages.Add(stage);
    public void AddProjectStages(IEnumerable<ProjectStage> stages) => _projectStages.AddRange(stages);

    /// <summary>Adds the version and, if not already there, the family it belongs to.</summary>
    public void AddScoringModel(ScoringModel model) => AddScoringModels([model]);

    /// <summary>Adds the versions and, once each, the families they belong to.</summary>
    public void AddScoringModels(IEnumerable<ScoringModel> models)
    {
        var added = models.ToList();
        _scoringModels.AddRange(added);
        _scoringModelFamilies.AddRange(added.Select(m => m.RequireFamily()).Distinct().Except(_scoringModelFamilies));
    }

    public void AddEmployee(Employee employee) => _employees.Add(employee);
    public void AddEmployees(IEnumerable<Employee> employees) => _employees.AddRange(employees);

    /// <summary>
    /// Empties the seeded lists and resets <see cref="SaveChangesCallCount"/>.
    /// </summary>
    public void Clear()
    {
        _expenditureCategories.Clear();
        _portfolios.Clear();
        _programs.Clear();
        _projects.Clear();
        _projectHealthChecks.Clear();
        _projectScores.Clear();
        _projectStatusHistory.Clear();
        _projectTasks.Clear();
        _projectTaskDependencies.Clear();
        _ppmTeams.Clear();
        _ppmStrategicThemes.Clear();
        _strategicInitiatives.Clear();
        _projectLifecycles.Clear();
        _projectStages.Clear();
        _scoringModels.Clear();
        _employees.Clear();
        _externalEmployeeBlacklistItems.Clear();
        _externalIdentityMappings.Clear();
        _personalAccessTokens.Clear();
        SaveChangesCallCount = 0;
    }

    /// <summary>
    /// Clears the seeded data; the fake holds no other resources.
    /// </summary>
    public void Dispose()
    {
        Clear();
        GC.SuppressFinalize(this);
    }

    #endregion
}
