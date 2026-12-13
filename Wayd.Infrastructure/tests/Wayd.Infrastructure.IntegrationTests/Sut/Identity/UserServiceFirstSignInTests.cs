using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Wayd.Common.Application.Exceptions;
using Wayd.Common.Application.Identity;
using Wayd.Common.Application.Identity.Bootstrap;
using Wayd.Common.Application.Identity.OidcProviders;
using Wayd.Common.Application.Identity.Users;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Domain.Authorization;
using Wayd.Infrastructure.Auth.Bootstrap;
using Wayd.Infrastructure.Auth.Local;
using Wayd.Infrastructure.Identity;
using Wayd.Infrastructure.IntegrationTests.Infrastructure;
using Wayd.Infrastructure.Persistence.Context;
using Wayd.Tests.Shared;

namespace Wayd.Infrastructure.IntegrationTests.Sut.Identity;

/// <summary>
/// The first Microsoft Entra ID sign-in on an install with no users is made its administrator, a decision that must be
/// serialised with first-run setup and with other first sign-ins on every instance. Each <see cref="Instance"/> has a
/// context and services of its own over the shared database, as a separate process would. The Entra provider has
/// auto-registration off, so whichever caller is not first is refused rather than registered.
/// </summary>
[Collection(nameof(SqlServerTestCollection))]
public sealed class UserServiceFirstSignInTests(SqlServerDbContextFixture fixture)
{
    private const string SetupToken = "configured-setup-token-0123456789abcdef";
    private const string TenantId = "33333333-3333-3333-3333-333333333333";

    private readonly SqlServerDbContextFixture _fixture = fixture;
    private readonly TestingDateTimeProvider _clock = new(new DateTime(2026, 12, 6, 9, 0, 0, DateTimeKind.Utc));

    [Fact]
    public async Task FirstSignIn_AndFirstRunSetup_AtOnce_CreateOneAdministrator()
    {
        // Arrange — the lock is held until both are queued for it, so they contend for the decision.
        var ct = TestContext.Current.CancellationToken;
        await ResetToEmptyInstall(ct);
        await using var setupInstance = Instance();
        await using var signInInstance = Instance();
        await setupInstance.Setup.PrepareFirstRunSetup(ct);
        await using var holder = _fixture.CreateContext();
        var held = await holder.BeginUnitOfWork(ct);
        await FirstRunSetupLock.Acquire(holder.Database, ct);

        // Act
        var setup = setupInstance.Setup.CompleteSetup(SetupToken, Administrator("setup@acme.example"), null, ct);
        var signIn = Attempt(() => signInInstance.Users.GetOrCreateFromPrincipalAsync(EntraPrincipal("founder@acme.example")));
        await WaitForLockWaiters(2, ct);
        var finishedWhileHeld = setup.IsCompleted || signIn.IsCompleted;
        await held.DisposeAsync();
        var setupResult = await setup;
        var signInError = await signIn;

        // Assert
        finishedWhileHeld.Should().BeFalse("neither may decide while another instance holds the setup lock");
        (setupResult.IsSuccess ^ signInError is null).Should().BeTrue("exactly one of them creates the first user");
        if (setupResult.IsFailure)
            setupResult.Error.Reason.Should().Be(FirstRunSetupFailure.AlreadyCompleted);
        else
            signInError.Should().BeOfType<ForbiddenException>();
        await AssertOneUserWhoIsAdmin(ct);
    }

    [Fact]
    public async Task TwoFirstSignIns_AtOnce_CreateOneAdministrator()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await ResetToEmptyInstall(ct);
        await using var first = Instance();
        await using var second = Instance();
        await using var holder = _fixture.CreateContext();
        var held = await holder.BeginUnitOfWork(ct);
        await FirstRunSetupLock.Acquire(holder.Database, ct);

        // Act
        var signIns = new[]
        {
            Attempt(() => first.Users.GetOrCreateFromPrincipalAsync(EntraPrincipal("first@acme.example"))),
            Attempt(() => second.Users.GetOrCreateFromPrincipalAsync(EntraPrincipal("second@acme.example"))),
        };
        await WaitForLockWaiters(2, ct);
        var finishedWhileHeld = signIns.Any(s => s.IsCompleted);
        await held.DisposeAsync();
        var errors = await Task.WhenAll(signIns);

        // Assert
        finishedWhileHeld.Should().BeFalse("neither may decide while another instance holds the setup lock");
        errors.Should().ContainSingle(e => e == null);
        errors.Should().ContainSingle(e => e is ForbiddenException);
        await AssertOneUserWhoIsAdmin(ct);
    }

    [Fact]
    public async Task FirstSignIn_IsRefused_OnceFirstRunSetupHasCreatedTheAdministrator()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await ResetToEmptyInstall(ct);
        await using var instance = Instance();
        await instance.Setup.PrepareFirstRunSetup(ct);
        (await instance.Setup.CompleteSetup(SetupToken, Administrator("setup@acme.example"), null, ct)).IsSuccess.Should().BeTrue();

        // Act
        await using var other = Instance();
        var act = () => other.Users.GetOrCreateFromPrincipalAsync(EntraPrincipal("founder@acme.example"));

        // Assert
        await act.Should().ThrowAsync<ForbiddenException>().WithMessage("*Registration is disabled*");
        await AssertOneUserWhoIsAdmin(ct);
    }

    /// <summary>
    /// Waits until <paramref name="count"/> sessions are queued for the first-run setup lock, so a test releases it
    /// only once every caller has passed its unlocked checks and is contending for the decision.
    /// </summary>
    private async Task WaitForLockWaiters(int count, CancellationToken cancellationToken)
    {
        await using var context = _fixture.CreateContext();
        var deadline = DateTime.UtcNow.AddSeconds(25);
        while (true)
        {
            var waiting = await context.Database
                .SqlQueryRaw<int>(
                    """
                    SELECT COUNT(*) AS [Value] FROM sys.dm_tran_locks
                    WHERE resource_type = N'APPLICATION' AND request_status = N'WAIT'
                      AND resource_description LIKE N'%Wayd.FirstRunSetup%'
                    """)
                .SingleAsync(cancellationToken);
            if (waiting >= count)
                return;

            DateTime.UtcNow.Should().BeBefore(deadline, $"{count} callers should be waiting for the setup lock, and {waiting} are");
            await Task.Delay(TimeSpan.FromMilliseconds(50), cancellationToken);
        }
    }

    /// <summary>Runs a sign-in to completion, returning what it threw rather than throwing it.</summary>
    private static async Task<Exception?> Attempt(Func<Task> signIn)
    {
        try
        {
            await signIn();
            return null;
        }
        catch (Exception ex)
        {
            return ex;
        }
    }

    private async Task AssertOneUserWhoIsAdmin(CancellationToken cancellationToken)
    {
        await using var context = _fixture.CreateContext();
        var user = await context.Users.SingleAsync(cancellationToken);
        var roles = await context.UserRoles
            .Where(ur => ur.UserId == user.Id)
            .Join(context.Roles, ur => ur.RoleId, r => r.Id, (_, r) => r.Name)
            .ToListAsync(cancellationToken);
        roles.Should().Equal(ApplicationRoles.Admin);
    }

    private async Task ResetToEmptyInstall(CancellationToken cancellationToken)
    {
        await _fixture.ResetIdentityData(cancellationToken);

        // Roles are seeded at startup, not by a migration, and the first user is granted Admin.
        await using var context = _fixture.CreateContext();
        if (!await context.Roles.AnyAsync(r => r.Name == ApplicationRoles.Admin, cancellationToken))
        {
            context.Roles.Add(new ApplicationRole(ApplicationRoles.Admin) { NormalizedName = ApplicationRoles.Admin.ToUpperInvariant() });
            await context.SaveChangesAsync(cancellationToken);
        }
    }

    /// <summary>One instance of the API: a context and services of its own over the shared database.</summary>
    private ApiInstance Instance()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped(_ => _fixture.CreateContext());
        services.AddIdentityCore<ApplicationUser>()
            .AddRoles<ApplicationRole>()
            .AddEntityFrameworkStores<WaydDbContext>();
        var provider = services.BuildServiceProvider();
        var scope = provider.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<WaydDbContext>();

        // Nobody is signed in during first-run setup or a first sign-in.
        var currentUser = new Mock<ICurrentUser>();
        currentUser.Setup(u => u.GetUserId()).Returns((string?)null);

        // No registered Entra provider resolves to a disabled registration policy; no employee matches.
        var users = new UserService(
            NullLogger<UserService>.Instance,
            null!, // SignInManager - not used here
            sp.GetRequiredService<UserManager<ApplicationUser>>(),
            sp.GetRequiredService<RoleManager<ApplicationRole>>(),
            db,
            new Mock<IDispatcher>().Object,
            _clock,
            currentUser.Object,
            new UserIdentityStore(db, NullLogger<UserIdentityStore>.Instance),
            new Mock<IOidcProviderRegistry>().Object,
            new Mock<IRefreshTokenStore>().Object);

        var setup = new BootstrapTokenService(
            db,
            users,
            Options.Create(new BootstrapSettings { Token = SetupToken }),
            _clock,
            new Mock<Wayd.Common.Application.FeatureManagement.IFeatureFlagCacheInvalidator>().Object,
            NullLogger<BootstrapTokenService>.Instance);

        return new ApiInstance(setup, users, provider, scope);
    }

    private static ClaimsPrincipal EntraPrincipal(string upn) => new(new ClaimsIdentity(
    [
        new Claim("oid", Guid.NewGuid().ToString()),
        new Claim("tid", TenantId),
        new Claim("upn", upn),
        new Claim("name", upn),
        new Claim("given_name", "First"),
        new Claim("family_name", "User"),
    ], "test"));

    private static CreateUserCommand Administrator(string email) => new()
    {
        FirstName = "First",
        LastName = "Admin",
        Email = email,
        LoginProvider = LoginProviders.Wayd,
        Password = "Password123!",
        MustChangePassword = false,
    };

    private sealed class ApiInstance(BootstrapTokenService setup, UserService users, ServiceProvider provider, AsyncServiceScope scope) : IAsyncDisposable
    {
        public BootstrapTokenService Setup { get; } = setup;

        public UserService Users { get; } = users;

        public async ValueTask DisposeAsync()
        {
            await scope.DisposeAsync();
            await provider.DisposeAsync();
        }
    }
}
