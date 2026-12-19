using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Wayd.Common.Domain.AppIntegrations;
using Wayd.Common.Domain.Employees;
using Wayd.Common.Domain.Identity;
using Wayd.Common.Domain.Scoring;
using Wayd.Organization.Application.Persistence;
using Wayd.Organization.Domain.Models;
using Wayd.Tests.Shared.Infrastructure;

namespace Wayd.Organization.Application.Tests.Infrastructure;

/// <summary>
/// An in-memory <see cref="IOrganizationDbContext"/> for handler unit tests: each DbSet reads a list the test
/// fills through the Add methods. <c>Include</c> is a no-op here, so a missing one goes unnoticed.
/// </summary>
public class FakeOrganizationDbContext : IOrganizationDbContext, IDisposable
{
    private readonly List<BaseTeam> _baseTeams = [];
    private readonly List<Team> _teams = [];
    private readonly List<TeamOfTeams> _teamOfTeams = [];
    private readonly List<TeamOperatingModel> _teamOperatingModels = [];
    private readonly List<TeamMemberRole> _teamMemberRoles = [];
    private readonly List<TeamMember> _teamMembers = [];
    private readonly List<HolidayCalendar> _holidayCalendars = [];
    private readonly List<EmployeeCapacity> _employeeCapacities = [];

    private readonly List<Employee> _employees = [];
    private readonly List<ExternalEmployeeBlacklistItem> _externalEmployeeBlacklistItems = [];
    private readonly List<ExternalIdentityMapping> _externalIdentityMappings = [];
    private readonly List<OidcProvider> _oidcProviders = [];
    private readonly List<PersonalAccessToken> _personalAccessTokens = [];
    private readonly List<User> _waydUsers = [];
    private readonly List<ScoringModelFamily> _scoringModelFamilies = [];
    private readonly List<ScoringModel> _scoringModels = [];

    public DbSet<BaseTeam> BaseTeams => _baseTeams.AsDbSet();
    public DbSet<Team> Teams => _teams.AsDbSet();
    public DbSet<TeamOfTeams> TeamOfTeams => _teamOfTeams.AsDbSet();
    public DbSet<TeamOperatingModel> TeamOperatingModels => _teamOperatingModels.AsDbSet();
    public DbSet<TeamMemberRole> TeamMemberRoles => _teamMemberRoles.AsDbSet();
    public DbSet<TeamMember> TeamMembers => _teamMembers.AsDbSet();
    public DbSet<HolidayCalendar> HolidayCalendars => _holidayCalendars.AsDbSet();
    public DbSet<EmployeeCapacity> EmployeeCapacities => _employeeCapacities.AsDbSet();
    public DbSet<EmployeeTeamAllocation> EmployeeTeamAllocations => _employeeCapacities.SelectMany(c => c.Allocations).ToList().AsDbSet();
    public DbSet<EmployeeTimeAway> EmployeeTimeAway => _employeeCapacities.SelectMany(c => c.TimeAway).ToList().AsDbSet();
    public DbSet<Employee> Employees => _employees.AsDbSet();
    public DbSet<ExternalEmployeeBlacklistItem> ExternalEmployeeBlacklistItems => _externalEmployeeBlacklistItems.AsDbSet();
    public DbSet<ExternalIdentityMapping> ExternalIdentityMappings => _externalIdentityMappings.AsDbSet();
    public DbSet<OidcProvider> OidcProviders => _oidcProviders.AsDbSet();
    public DbSet<PersonalAccessToken> PersonalAccessTokens => _personalAccessTokens.AsDbSet();
    public DbSet<User> WaydUsers => _waydUsers.AsDbSet();
    public DbSet<ScoringModelFamily> ScoringModelFamilies => _scoringModelFamilies.AsDbSet();
    public DbSet<ScoringModel> ScoringModels => _scoringModels.AsDbSet();

    // A ChangeTracker cannot be built without a real context; a handler that touches it needs an integration test.
    public ChangeTracker ChangeTracker => null!;

    public DatabaseFacade Database => throw new NotImplementedException("Database operations are not supported in FakeOrganizationDbContext. Use integration tests with a real DbContext for database-specific functionality.");

    /// <summary>
    /// How many times SaveChangesAsync has been called, for asserting when a handler saves.
    /// </summary>
    public int SaveChangesCallCount { get; private set; }

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        SaveChangesCallCount++;

        // A stand-in count: no Organization handler reads the number saved.
        var count = _baseTeams.Count + _teams.Count + _teamOfTeams.Count + _teamOperatingModels.Count +
                    _teamMemberRoles.Count + _teamMembers.Count +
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

    public void AddBaseTeam(BaseTeam baseTeam) => _baseTeams.Add(baseTeam);
    public void AddBaseTeams(IEnumerable<BaseTeam> baseTeams) => _baseTeams.AddRange(baseTeams);

    public void AddTeam(Team team)
    {
        _teams.Add(team);
        _baseTeams.Add(team);
    }

    public void AddTeams(IEnumerable<Team> teams)
    {
        _teams.AddRange(teams);
        _baseTeams.AddRange(teams);
    }

    public void AddTeamOfTeams(TeamOfTeams teamOfTeams)
    {
        _teamOfTeams.Add(teamOfTeams);
        _baseTeams.Add(teamOfTeams);
    }

    public void AddTeamOfTeams(IEnumerable<TeamOfTeams> teamOfTeams)
    {
        _teamOfTeams.AddRange(teamOfTeams);
        _baseTeams.AddRange(teamOfTeams);
    }

    public void AddTeamOperatingModel(TeamOperatingModel operatingModel) => _teamOperatingModels.Add(operatingModel);

    public void AddHolidayCalendar(HolidayCalendar calendar) => _holidayCalendars.Add(calendar);

    public void AddEmployeeCapacity(EmployeeCapacity capacity) => _employeeCapacities.Add(capacity);
    public void AddTeamOperatingModels(IEnumerable<TeamOperatingModel> operatingModels) => _teamOperatingModels.AddRange(operatingModels);

    public void AddTeamMemberRole(TeamMemberRole role) => _teamMemberRoles.Add(role);
    public void AddTeamMemberRoles(IEnumerable<TeamMemberRole> roles) => _teamMemberRoles.AddRange(roles);

    public void AddTeamMember(TeamMember member) => _teamMembers.Add(member);
    public void AddTeamMembers(IEnumerable<TeamMember> members) => _teamMembers.AddRange(members);

    public void AddEmployee(Employee employee) => _employees.Add(employee);
    public void AddEmployees(IEnumerable<Employee> employees) => _employees.AddRange(employees);

    /// <summary>
    /// Clears all entities from the fake context and resets counters.
    /// Useful for test cleanup or test isolation.
    /// </summary>
    public void Clear()
    {
        _baseTeams.Clear();
        _teams.Clear();
        _teamOfTeams.Clear();
        _teamOperatingModels.Clear();
        _teamMemberRoles.Clear();
        _teamMembers.Clear();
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
