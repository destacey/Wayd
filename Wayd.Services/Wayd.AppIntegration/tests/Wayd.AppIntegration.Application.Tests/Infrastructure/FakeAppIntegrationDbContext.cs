using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Wayd.AppIntegration.Application.Persistence;
using Wayd.AppIntegration.Domain.Models;
using Wayd.AppIntegration.Domain.Models.AzureOpenAI;
using Wayd.AppIntegration.Domain.Models.Entra;
using Wayd.AppIntegration.Domain.Models.Workday;
using Wayd.AppIntegration.Domain.Models.Teams;
using Wayd.Common.Domain.AppIntegrations;
using Wayd.Common.Domain.Employees;
using Wayd.Common.Domain.Identity;
using Wayd.Common.Domain.Scoring;
using Wayd.Tests.Shared.Infrastructure;

namespace Wayd.AppIntegration.Application.Tests.Infrastructure;

/// <summary>
/// A test double for IAppIntegrationDbContext that provides in-memory collections for all DbSets.
/// This eliminates the need for complex Moq setups in tests and is reusable across all AppIntegration domain tests.
/// </summary>
public class FakeAppIntegrationDbContext : IAppIntegrationDbContext, IDisposable
{
    // AppIntegration domain entities
    private readonly List<Connection> _connections = [];
    private readonly List<AzureDevOpsBoardsConnection> _azureDevOpsBoardsConnections = [];
    private readonly List<AzureOpenAIConnection> _azureOpenAIConnections = [];
    private readonly List<EntraConnection> _entraConnections = [];
    private readonly List<WorkdayConnection> _workdayConnections = [];
    private readonly List<TeamsConnection> _teamsConnections = [];
    private readonly List<SyncRun> _syncRuns = [];
    private readonly List<ConnectionHistoryCursor> _connectionHistoryCursors = [];
    private readonly List<ExternalSystem> _externalSystems = [];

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
    public DbSet<Connection> Connections => _connections.AsDbSet();
    public DbSet<AzureDevOpsBoardsConnection> AzureDevOpsBoardsConnections => _azureDevOpsBoardsConnections.AsDbSet();
    public DbSet<AzureOpenAIConnection> AzureOpenAIConnections => _azureOpenAIConnections.AsDbSet();
    public DbSet<EntraConnection> EntraConnections => _entraConnections.AsDbSet();
    public DbSet<WorkdayConnection> WorkdayConnections => _workdayConnections.AsDbSet();
    public DbSet<TeamsConnection> TeamsConnections => _teamsConnections.AsDbSet();
    public DbSet<SyncRun> SyncRuns => _syncRuns.AsDbSet();
    public DbSet<ConnectionHistoryCursor> ConnectionHistoryCursors => _connectionHistoryCursors.AsDbSet();
    public DbSet<ExternalSystem> ExternalSystems => _externalSystems.AsDbSet();
    public DbSet<Employee> Employees => _employees.AsDbSet();
    public DbSet<ExternalEmployeeBlacklistItem> ExternalEmployeeBlacklistItems => _externalEmployeeBlacklistItems.AsDbSet();
    public DbSet<ExternalIdentityMapping> ExternalIdentityMappings => _externalIdentityMappings.AsDbSet();
    public DbSet<OidcProvider> OidcProviders => _oidcProviders.AsDbSet();
    public DbSet<PersonalAccessToken> PersonalAccessTokens => _personalAccessTokens.AsDbSet();
    public DbSet<User> WaydUsers => _waydUsers.AsDbSet();
    public DbSet<ScoringModelFamily> ScoringModelFamilies => _scoringModelFamilies.AsDbSet();
    public DbSet<ScoringModel> ScoringModels => _scoringModels.AsDbSet();

    // No real tracker can be built without a provider, so this is null; handlers null-check it.
    public ChangeTracker ChangeTracker => null!;

    public DatabaseFacade Database => throw new NotImplementedException("Database operations are not supported in FakeAppIntegrationDbContext. Use integration tests with a real DbContext for database-specific functionality.");

    /// <summary>
    /// Gets the number of times SaveChangesAsync has been called.
    /// Useful for asserting that the handler saved changes at the expected times.
    /// </summary>
    public int SaveChangesCallCount { get; private set; }

    /// <summary>
    /// When set, the next save throws it instead of saving, as a real context does when, say, another write to
    /// a row with a row version committed first.
    /// </summary>
    public Exception? SaveChangesException { get; set; }

    /// <summary>
    /// Thrown by the next saves in turn, one each, for a test that needs more than one save to fail.
    /// </summary>
    public Queue<Exception> SaveChangesExceptions { get; } = new();

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        SaveChangesCallCount++;

        if (SaveChangesException is { } exception)
        {
            SaveChangesException = null;
            throw exception;
        }

        if (SaveChangesExceptions.TryDequeue(out var queued))
            throw queued;

        // Return the total number of entities as a simple success indicator
        var count = _connections.Count + _azureDevOpsBoardsConnections.Count + _employees.Count +
                    _externalEmployeeBlacklistItems.Count + _externalIdentityMappings.Count + _personalAccessTokens.Count;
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

    // Connection
    public void AddConnection(Connection connection) => _connections.Add(connection);
    public void AddConnections(IEnumerable<Connection> connections) => _connections.AddRange(connections);

    // AzureDevOpsBoardsConnection
    public void AddAzureDevOpsBoardsConnection(AzureDevOpsBoardsConnection connection) => _azureDevOpsBoardsConnections.Add(connection);
    public void AddAzureDevOpsBoardsConnections(IEnumerable<AzureDevOpsBoardsConnection> connections) => _azureDevOpsBoardsConnections.AddRange(connections);

    // AzureOpenAIConnection
    public void AddAzureOpenAIConnection(AzureOpenAIConnection connection) => _azureOpenAIConnections.Add(connection);
    public void AddAzureOpenAIConnections(IEnumerable<AzureOpenAIConnection> connections) => _azureOpenAIConnections.AddRange(connections);

    // EntraConnection
    public void AddEntraConnection(EntraConnection connection) => _entraConnections.Add(connection);
    public void AddEntraConnections(IEnumerable<EntraConnection> connections) => _entraConnections.AddRange(connections);

    // WorkdayConnection
    public void AddWorkdayConnection(WorkdayConnection connection) => _workdayConnections.Add(connection);
    public void AddWorkdayConnections(IEnumerable<WorkdayConnection> connections) => _workdayConnections.AddRange(connections);

    public void AddTeamsConnection(TeamsConnection connection) => _teamsConnections.Add(connection);

    // SyncRun
    public void AddSyncRun(SyncRun syncRun) => _syncRuns.Add(syncRun);
    public void AddSyncRuns(IEnumerable<SyncRun> syncRuns) => _syncRuns.AddRange(syncRuns);

    // ConnectionHistoryCursor
    public void AddConnectionHistoryCursor(ConnectionHistoryCursor cursor) => _connectionHistoryCursors.Add(cursor);

    // ExternalSystem helpers
    public void AddExternalSystem(ExternalSystem system) => _externalSystems.Add(system);

    public void AddExternalIdentityMappings(IEnumerable<ExternalIdentityMapping> mappings) => _externalIdentityMappings.AddRange(mappings);

    // Employee
    public void AddEmployee(Employee employee) => _employees.Add(employee);
    public void AddEmployees(IEnumerable<Employee> employees) => _employees.AddRange(employees);

    /// <summary>
    /// Clears all entities from the fake context and resets counters.
    /// Useful for test cleanup or test isolation.
    /// </summary>
    public void Clear()
    {
        _connections.Clear();
        _azureDevOpsBoardsConnections.Clear();
        _azureOpenAIConnections.Clear();
        _entraConnections.Clear();
        _workdayConnections.Clear();
        _teamsConnections.Clear();
        _syncRuns.Clear();
        _connectionHistoryCursors.Clear();
        _externalSystems.Clear();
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
