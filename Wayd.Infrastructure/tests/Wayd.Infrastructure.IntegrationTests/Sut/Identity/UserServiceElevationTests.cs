using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using NodaTime;
using Wayd.Common.Application.Identity;
using Wayd.Common.Application.Identity.Elevation;
using Wayd.Common.Application.Identity.OidcProviders;
using Wayd.Common.Application.Identity.Roles;
using Wayd.Common.Application.Identity.Users;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Domain.Authorization;
using Wayd.Common.Domain.Events.Identity;
using Wayd.Infrastructure.Auth.Local;
using Wayd.Infrastructure.Identity;
using Wayd.Infrastructure.IntegrationTests.Infrastructure;
using Wayd.Infrastructure.Persistence.Context;

namespace Wayd.Infrastructure.IntegrationTests.Sut.Identity;

/// <summary>
/// What an account change does to an elevation that is on, or is being turned on at that moment. Both rest on the
/// database: the transaction and the lock.
/// </summary>
[Collection(nameof(SqlServerTestCollection))]
public sealed class UserServiceElevationTests(SqlServerDbContextFixture fixture) : IAsyncLifetime
{
    private static readonly Instant _now = Instant.FromUtc(2026, 12, 26, 12, 0);

    private readonly SqlServerDbContextFixture _fixture = fixture;
    private readonly Mock<ICurrentUser> _currentUser = new();
    private ServiceProvider _provider = null!;
    private AsyncServiceScope _scope;

    private WaydDbContext Db => _scope.ServiceProvider.GetRequiredService<WaydDbContext>();

    public async ValueTask InitializeAsync()
    {
        await _fixture.ResetIdentityData(TestContext.Current.CancellationToken);

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped(_ => _fixture.CreateContext());
        services.AddIdentityCore<ApplicationUser>()
            .AddRoles<ApplicationRole>()
            .AddEntityFrameworkStores<WaydDbContext>();
        _provider = services.BuildServiceProvider();
        _scope = _provider.CreateAsyncScope();
        _currentUser.Setup(u => u.GetUserId()).Returns("integration-test-user");
    }

    public async ValueTask DisposeAsync()
    {
        await _scope.DisposeAsync();
        await _provider.DisposeAsync();
    }

    [Fact]
    public async Task Deactivating_EndsTheElevation_SoReactivatingDoesNotRestoreIt()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var user = await SeedUser(await SeedRole(ElevationArea.Roadmaps));
        var sut = CreateUserService();
        (await sut.StartElevation(user.Id, Start(ElevationArea.Roadmaps), ct)).IsSuccess.Should().BeTrue();

        // Act
        var deactivated = await sut.DeactivateUserAsync(new DeactivateUserCommand(user.Id), ct);
        var activated = await sut.ActivateUserAsync(new ActivateUserCommand(user.Id), ct);

        // Assert
        deactivated.IsSuccess.Should().BeTrue();
        activated.IsSuccess.Should().BeTrue();
        (await sut.GetElevation(user.Id, ct)).Active.Should().BeNull();
        (await EndedEvents(user.Id, ct)).Should().Be(1);
    }

    [Theory]
    [InlineData("user's roles")]
    [InlineData("role's members")]
    [InlineData("role's permissions")]
    public async Task LosingAnElevatedArea_EndsTheElevation_SoGettingItBackDoesNotRestoreIt(string through)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var lost = await SeedRole(ElevationArea.Roadmaps);
        var kept = await SeedRole(ElevationArea.StoryMaps);
        var user = await SeedUser(lost, kept);
        var sut = CreateUserService();
        (await sut.StartElevation(user.Id, Start(ElevationArea.Roadmaps, ElevationArea.StoryMaps), ct)).IsSuccess.Should().BeTrue();

        // Act
        switch (through)
        {
            case "user's roles":
                await sut.AssignRolesAsync(new AssignUserRolesCommand(user.Id, [kept.Name!]), ct);
                break;
            case "role's members":
                await sut.ManageRoleUsersAsync(new ManageRoleUsersCommand(lost.Id, [], [user.Id]), ct);
                break;
            default:
                await CreateRoleService().UpdatePermissions(new UpdateRolePermissionsCommand(lost.Id, []), ct);
                break;
        }

        // Assert
        (await StoredEnd(user.Id, ct)).Should().Be(_now);
        (await EndedEvents(user.Id, ct)).Should().Be(1);
    }

    [Fact]
    public async Task AnElevationFromBeforeTimeAwayWasTakenOut_KeepsItsOtherAreas_ThroughARoleChange()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var kept = await SeedRole(ElevationArea.Roadmaps);
        var user = await SeedUser(await SeedRole(ElevationArea.StoryMaps), kept);
        await Store(user.Id, ElevationArea.Roadmaps, ct);
        await using (var context = _fixture.CreateContext())
        {
            (await context.AccessElevations.SingleAsync(e => e.UserId == user.Id, ct)).Areas = [ElevationArea.Roadmaps, ElevationArea.TimeAway];
            await context.SaveChangesAsync(ct);
        }

        var sut = CreateUserService();

        // Act
        await sut.AssignRolesAsync(new AssignUserRolesCommand(user.Id, [kept.Name!]), ct);
        var elevation = await sut.GetElevation(user.Id, ct);

        // Assert
        elevation.Active!.Areas.Should().Equal(ElevationArea.Roadmaps);
        elevation.AvailableAreas.Select(a => a.Code).Should().Equal(ElevationArea.Roadmaps);
        (await EndedEvents(user.Id, ct)).Should().Be(0);
    }

    [Fact]
    public async Task LosingARole_KeepsTheElevation_WhileAnotherRoleGrantsItsAreas()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var kept = await SeedRole(ElevationArea.Roadmaps);
        var user = await SeedUser(await SeedRole(ElevationArea.Roadmaps, ElevationArea.StoryMaps), kept);
        var sut = CreateUserService();
        (await sut.StartElevation(user.Id, Start(ElevationArea.Roadmaps), ct)).IsSuccess.Should().BeTrue();

        // Act
        await sut.AssignRolesAsync(new AssignUserRolesCommand(user.Id, [kept.Name!]), ct);

        // Assert
        (await sut.GetElevation(user.Id, ct)).Active!.Areas.Should().Equal(ElevationArea.Roadmaps);
        (await EndedEvents(user.Id, ct)).Should().Be(0);
    }

    [Fact]
    public async Task Start_Succeeds_WhenTheStoredElevationCoversNothingStillGranted()
    {
        // Arrange — reads as off, so it must not block turning it on
        var ct = TestContext.Current.CancellationToken;
        var user = await SeedUser(await SeedRole(ElevationArea.StoryMaps));
        await Store(user.Id, ElevationArea.Roadmaps, ct);

        // Act
        var result = await CreateUserService().StartElevation(user.Id, Start(ElevationArea.StoryMaps), ct);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Active!.Areas.Should().Equal(ElevationArea.StoryMaps);
    }

    /// <summary>
    /// Each has to wait for whoever holds the lock before it writes, or an elevation could be saved on a grant being
    /// taken away and come back with it.
    /// </summary>
    [Theory]
    [InlineData("start")]
    [InlineData("add")]
    [InlineData("end")]
    [InlineData("deactivate")]
    [InlineData("user's roles")]
    [InlineData("role's members")]
    [InlineData("role's permissions")]
    public async Task EveryChangeToAnElevationOrItsGrants_WaitsForTheLock(string change)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var role = await SeedRole(ElevationArea.Roadmaps, ElevationArea.StoryMaps);
        var user = await SeedUser(role);
        if (change != "start")
            await Store(user.Id, ElevationArea.Roadmaps, ct);
        var sut = CreateUserService();
        await using var holder = _fixture.CreateContext();
        var held = await holder.BeginUnitOfWork(ct);
        await holder.AcquireElevationLock(ct);

        // Act
        Task running = change switch
        {
            "start" => sut.StartElevation(user.Id, Start(ElevationArea.Roadmaps), ct),
            "add" => sut.AddElevationAreas(user.Id, [ElevationArea.StoryMaps], ct),
            "end" => sut.EndElevation(user.Id, ct),
            "deactivate" => sut.DeactivateUserAsync(new DeactivateUserCommand(user.Id), ct),
            "user's roles" => sut.AssignRolesAsync(new AssignUserRolesCommand(user.Id, []), ct),
            "role's members" => sut.ManageRoleUsersAsync(new ManageRoleUsersCommand(role.Id, [], [user.Id]), ct),
            _ => CreateRoleService().UpdatePermissions(new UpdateRolePermissionsCommand(role.Id, []), ct),
        };
        var waited = await _fixture.WaitsForElevationLock(running, ct);
        await held.DisposeAsync();
        await running;

        // Assert
        waited.Should().BeTrue();
    }

    [Theory]
    [InlineData("grant", false)]
    [InlineData("grant", true)]
    [InlineData("account", false)]
    [InlineData("account", true)]
    public async Task StartOrAdd_IsRefused_WhenWhatItWaitedForTookTheGrantAway(string taken, bool adding)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var role = await SeedRole(ElevationArea.Roadmaps, ElevationArea.StoryMaps);
        var user = await SeedUser(role);
        if (adding)
            await Store(user.Id, ElevationArea.Roadmaps, ct);
        var sut = CreateUserService();
        await using var revoking = _fixture.CreateContext();
        await using var unitOfWork = await revoking.BeginUnitOfWork(ct);
        await revoking.AcquireElevationLock(ct);

        // Act
        var running = adding
            ? sut.AddElevationAreas(user.Id, [ElevationArea.StoryMaps], ct)
            : sut.StartElevation(user.Id, Start(ElevationArea.StoryMaps), ct);
        await _fixture.WaitsForElevationLock(running, ct);
        if (taken == "grant")
            await revoking.RoleClaims.Where(c => c.RoleId == role.Id).ExecuteDeleteAsync(ct);
        else
            await revoking.Users.Where(u => u.Id == user.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.IsActive, false), ct);
        await unitOfWork.CommitAsync(ct);
        var result = await running;

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("do not let you elevate");
    }

    [Fact]
    public async Task Start_Throws_WhenTheDatabaseRefusesTheSaveForAnotherReason()
    {
        // Arrange — a stored row, and a reason longer than its column
        var ct = TestContext.Current.CancellationToken;
        var user = await SeedUser(await SeedRole(ElevationArea.Roadmaps));
        await Store(user.Id, ElevationArea.Roadmaps, ct, ended: true);
        var command = new StartElevationCommand([ElevationArea.Roadmaps], new string('x', 5000), ElevationDuration.OneHour);

        // Act
        var act = () => CreateUserService().StartElevation(user.Id, command, ct);

        // Assert
        await act.Should().ThrowAsync<DbUpdateException>();
    }

    private static StartElevationCommand Start(params ElevationArea[] areas) => new(areas, "Clean up", ElevationDuration.OneHour);

    private IDateTimeProvider Clock()
    {
        var clock = new Mock<IDateTimeProvider>();
        clock.SetupGet(d => d.Now).Returns(_now);
        return clock.Object;
    }

    private UserService CreateUserService() => new(
        NullLogger<UserService>.Instance,
        null!, // SignInManager - not used here
        _scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>(),
        _scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>(),
        Db,
        new Mock<IDispatcher>().Object,
        Clock(),
        _currentUser.Object,
        new UserIdentityStore(Db, NullLogger<UserIdentityStore>.Instance),
        new Mock<IOidcProviderRegistry>().Object,
        new Mock<IRefreshTokenStore>().Object);

    private RoleService CreateRoleService() => new(
        _scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>(),
        _scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>(),
        Db,
        new Mock<IOidcProviderDefaultRoleChecker>().Object,
        _currentUser.Object,
        Clock(),
        NullLogger<RoleService>.Instance);

    private async Task<ApplicationRole> SeedRole(params ElevationArea[] areas)
    {
        var role = new ApplicationRole($"Elevation-{Guid.NewGuid():N}");
        (await _scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>().CreateAsync(role)).Succeeded.Should().BeTrue();
        Db.RoleClaims.AddRange(areas.Select(area => new ApplicationRoleClaim
        {
            RoleId = role.Id,
            ClaimType = ApplicationClaims.Permission,
            ClaimValue = ApplicationPermissions.PermissionFor(area),
        }));
        await Db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return role;
    }

    private async Task<ApplicationUser> SeedUser(params ApplicationRole[] roles)
    {
        var manager = _scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var email = $"{Guid.NewGuid():N}@acme.example";
        var user = new ApplicationUser { UserName = email, Email = email, IsActive = true, LoginProvider = LoginProviders.Wayd };
        (await manager.CreateAsync(user)).Succeeded.Should().BeTrue();
        (await manager.AddToRolesAsync(user, roles.Select(r => r.Name!))).Succeeded.Should().BeTrue();
        return user;
    }

    private async Task Store(string userId, ElevationArea area, CancellationToken cancellationToken, bool ended = false)
    {
        await using var context = _fixture.CreateContext();
        context.AccessElevations.Add(new AccessElevation
        {
            UserId = userId,
            Areas = [area],
            Reason = "Another browser",
            StartedAt = _now - Duration.FromHours(2),
            EndsAt = ended ? _now - Duration.FromHours(1) : _now + Duration.FromHours(1),
        });
        await context.SaveChangesAsync(cancellationToken);
    }

    private async Task<Instant> StoredEnd(string userId, CancellationToken cancellationToken)
    {
        await using var context = _fixture.CreateContext();
        return await context.AccessElevations.Where(e => e.UserId == userId).Select(e => e.EndsAt).SingleAsync(cancellationToken);
    }

    private async Task<int> EndedEvents(string userId, CancellationToken cancellationToken)
    {
        await using var context = _fixture.CreateContext();
        var id = Guid.Parse(userId);
        return await context.ActivityLogs.CountAsync(
            a => a.AggregateId == id && a.EventType == nameof(ApplicationUserElevationEndedEvent), cancellationToken);
    }
}
