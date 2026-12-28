using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Wayd.Common.Application.Identity.OidcProviders;
using Wayd.Common.Application.Identity.Roles;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Domain.Activities;
using Wayd.Common.Domain.Authorization;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Events.Identity;
using Wayd.Infrastructure.Identity;
using Wayd.Infrastructure.IntegrationTests.Infrastructure;
using Wayd.Infrastructure.Persistence.Context;
using Wayd.Infrastructure.Persistence.Initialization;

namespace Wayd.Infrastructure.IntegrationTests.Sut.Persistence;

/// <summary>
/// A role that grants a permission Wayd no longer defines loses only that one at startup, with its Activity saying so,
/// and can be edited again.
/// </summary>
[Collection(nameof(SqlServerTestCollection))]
public sealed class RetiredPermissionSeederTests(SqlServerDbContextFixture fixture)
{
    private const string Retired = "Permissions.EmployeeTimeAway.Administer";
    private const string Replacement = "Permissions.EmployeeTimeAway.Manage";
    private const string Kept = "Permissions.Employees.View";

    private static readonly Instant Now = Instant.FromUtc(2026, 12, 28, 12, 0);

    private readonly SqlServerDbContextFixture _fixture = fixture;

    [Fact]
    public async Task Initialize_TakesTheRetiredPermissionOffEveryRole_Once_AndRecordsIt()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var first = await SeedRole(Retired, Kept);
        var second = await SeedRole(Retired);
        var untouched = await SeedRole(Kept);

        // Act
        await Seed(ct);
        await Seed(ct);

        // Assert
        (await PermissionsOf(first, ct)).Should().Equal(Kept);
        (await PermissionsOf(second, ct)).Should().BeEmpty();
        (await PermissionsOf(untouched, ct)).Should().Equal(Kept);

        var entry = (await ActivityOf(first, ct)).Should().ContainSingle().Subject;
        entry.EventType.Should().Be(nameof(ApplicationRolePermissionsChangedEvent));
        entry.Payload.Should().Contain(Retired).And.NotContain(Replacement);
        (await ActivityOf(second, ct)).Should().ContainSingle();
        (await ActivityOf(untouched, ct)).Should().BeEmpty();
    }

    [Fact]
    public async Task Initialize_StillCleansEveryRole_WhenOneIsEditedMeanwhile()
    {
        // Arrange — someone takes the permission off one of the roles just as the seeder saves
        var ct = TestContext.Current.CancellationToken;
        var edited = await SeedRole(Retired, Kept);
        var other = await SeedRole(Retired, Kept);
        await using var context = _fixture.CreateContext();
        var interfered = false;
        context.SavingChanges += (_, _) =>
        {
            if (interfered)
                return;
            interfered = true;
            using var editing = _fixture.CreateContext();
            editing.RoleClaims.Where(c => c.RoleId == edited && c.ClaimValue == Retired).ExecuteDelete();
        };

        // Act
        await CreateSeeder().Initialize(context, Clock(), ct);

        // Assert
        interfered.Should().BeTrue();
        (await PermissionsOf(edited, ct)).Should().Equal(Kept);
        (await PermissionsOf(other, ct)).Should().Equal(Kept);
        (await ActivityOf(edited, ct)).Should().BeEmpty("the seeder took nothing off it");
        (await ActivityOf(other, ct)).Should().ContainSingle();
    }

    [Fact]
    public async Task SavingARole_LeavesOutARetiredPermission_RatherThanRefuseIt()
    {
        // Arrange — an instance still on the version before put it back after startup
        var ct = TestContext.Current.CancellationToken;
        var roleId = await SeedRole(Retired);

        // Act
        var refusal = await UpdatePermissions(roleId, [Retired, Kept], ct);

        // Assert
        refusal.Should().BeNull();
        (await PermissionsOf(roleId, ct)).Should().Equal(Kept);
    }

    [Fact]
    public async Task ARoleThatHeldIt_CanThenBeGivenAndDeniedItsReplacement()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var roleId = await SeedRole(Retired, Kept);
        await Seed(ct);

        // Act
        var granted = await UpdatePermissions(roleId, [Kept, Replacement], ct);
        var held = await PermissionsOf(roleId, ct);
        var taken = await UpdatePermissions(roleId, [Kept], ct);

        // Assert
        granted.Should().BeNull();
        taken.Should().BeNull();
        held.Should().BeEquivalentTo(Kept, Replacement);
        (await PermissionsOf(roleId, ct)).Should().Equal(Kept);
        (await ActivityOf(roleId, ct)).Should().HaveCount(3);
    }

    private async Task Seed(CancellationToken ct)
    {
        await using var context = _fixture.CreateContext();
        await CreateSeeder().Initialize(context, Clock(), ct);
    }

    private static RetiredPermissionSeeder CreateSeeder() => new(NullLogger<RetiredPermissionSeeder>.Instance);

    private static IDateTimeProvider Clock() => Mock.Of<IDateTimeProvider>(d => d.Now == Now);

    private async Task<string> SeedRole(params string[] permissions)
    {
        await using var context = _fixture.CreateContext();
        var role = new ApplicationRole($"Retired-{Guid.NewGuid():N}");
        context.Roles.Add(role);
        context.RoleClaims.AddRange(permissions.Select(p => new ApplicationRoleClaim
        {
            RoleId = role.Id,
            ClaimType = ApplicationClaims.Permission,
            ClaimValue = p,
        }));
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        return role.Id;
    }

    /// <summary>Saves the role's permissions as its page does, and answers with the refusal, or null when saved.</summary>
    private async Task<string?> UpdatePermissions(string roleId, string[] permissions, CancellationToken ct)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped(_ => _fixture.CreateContext());
        services.AddIdentityCore<ApplicationUser>().AddRoles<ApplicationRole>().AddEntityFrameworkStores<WaydDbContext>();
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();

        var sut = new RoleService(
            scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>(),
            scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>(),
            scope.ServiceProvider.GetRequiredService<WaydDbContext>(),
            Mock.Of<IOidcProviderDefaultRoleChecker>(),
            Mock.Of<ICurrentUser>(u => u.GetUserId() == "integration-test-user"),
            Clock(),
            NullLogger<RoleService>.Instance);
        var result = await sut.UpdatePermissions(new UpdateRolePermissionsCommand(roleId, [.. permissions]), ct);
        return result.IsFailure ? result.Error : null;
    }

    private async Task<List<string?>> PermissionsOf(string roleId, CancellationToken ct)
    {
        await using var context = _fixture.CreateContext();
        return await context.RoleClaims.Where(c => c.RoleId == roleId).Select(c => c.ClaimValue).ToListAsync(ct);
    }

    private async Task<List<ActivityLogEntry>> ActivityOf(string roleId, CancellationToken ct)
    {
        await using var context = _fixture.CreateContext();
        var id = Guid.Parse(roleId);
        return await context.ActivityLogs.AsNoTracking().Where(a => a.AggregateId == id).ToListAsync(ct);
    }
}
