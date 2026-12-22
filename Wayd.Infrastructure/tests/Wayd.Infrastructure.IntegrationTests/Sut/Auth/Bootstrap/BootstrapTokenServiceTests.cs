using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Wayd.Common.Application.FeatureManagement;
using Wayd.Common.Application.Identity;
using Wayd.Common.Application.Identity.Bootstrap;
using Wayd.Common.Application.Identity.OidcProviders;
using Wayd.Common.Application.Identity.Users;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Domain.Authorization;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Events.ModuleManagement;
using Wayd.Common.Domain.ModuleManagement;
using Wayd.Infrastructure.Auth.Bootstrap;
using Wayd.Infrastructure.Auth.Local;
using Wayd.Infrastructure.Identity;
using Wayd.Infrastructure.IntegrationTests.Infrastructure;
using Wayd.Infrastructure.Persistence.Context;
using Wayd.Tests.Shared;

namespace Wayd.Infrastructure.IntegrationTests.Sut.Auth.Bootstrap;

/// <summary>
/// First-run setup across instances of the API. Each <see cref="Instance"/> has a context and services of its own, as a
/// separate process would, and they share only the database: the token, the lock and the "no user exists" check all
/// have to hold there, which the in-memory provider cannot show.
/// </summary>
[Collection(nameof(SqlServerTestCollection))]
public sealed class BootstrapTokenServiceTests(SqlServerDbContextFixture fixture)
{
    private const string ConfiguredToken = "configured-setup-token-0123456789abcdef";

    private readonly SqlServerDbContextFixture _fixture = fixture;
    private readonly TestingDateTimeProvider _clock = new(new DateTime(2026, 12, 6, 9, 0, 0, DateTimeKind.Utc));
    private readonly TokenLog _log = new();
    private readonly Mock<IFeatureFlagCacheInvalidator> _featureFlagCache = new();

    [Fact]
    public async Task PrepareFirstRunSetup_IssuesOneToken_ThatEveryInstanceAcceptsAfterARestart()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await ResetToEmptyInstall(ct);
        await using (var first = Instance())
            await first.Service.PrepareFirstRunSetup(ct);

        // Act — the second instance starts later, as after a restart or a scale from zero.
        await using var second = Instance();
        await second.Service.PrepareFirstRunSetup(ct);
        var result = await second.Service.CompleteSetup(_log.Tokens.Single(), Administrator("first@acme.example"), null, ct);

        // Assert
        _log.Tokens.Should().ContainSingle("a token still valid is not reissued, and only its hash is kept to show again");
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error.Message : null);
        await using var context = _fixture.CreateContext();
        (await context.Users.CountAsync(ct)).Should().Be(1);
        (await context.BootstrapTokens.AnyAsync(ct)).Should().BeFalse("setup consumes the token in the same transaction");
    }

    [Fact]
    public async Task PrepareFirstRunSetup_StoresOnlyTheTokensHash()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await ResetToEmptyInstall(ct);
        await using var instance = Instance();

        // Act
        await instance.Service.PrepareFirstRunSetup(ct);

        // Assert
        await using var context = _fixture.CreateContext();
        var stored = await context.BootstrapTokens.SingleAsync(ct);
        stored.TokenHash.Should().NotContain(_log.Tokens.Single()).And.HaveLength(64);
        stored.ExpiresAt.Should().Be(_clock.Now + Duration.FromHours(24));
    }

    [Fact]
    public async Task CompleteSetup_IsRefusedAsCompleted_OnceTheFirstAdministratorExists()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await ResetToEmptyInstall(ct);
        await using var instance = Instance();
        await instance.Service.PrepareFirstRunSetup(ct);
        var token = _log.Tokens.Single();
        (await instance.Service.CompleteSetup(token, Administrator("first@acme.example"), null, ct)).IsSuccess.Should().BeTrue();

        // Act
        await using var other = Instance();
        var result = await other.Service.CompleteSetup(token, Administrator("second@acme.example"), null, ct);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Reason.Should().Be(FirstRunSetupFailure.AlreadyCompleted);
    }

    [Fact]
    public async Task CompleteSetup_RefusesAWrongToken_AndKeepsTheRightOneValid()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await ResetToEmptyInstall(ct);
        await using var instance = Instance();
        await instance.Service.PrepareFirstRunSetup(ct);

        // Act
        var wrong = await instance.Service.CompleteSetup("not-the-token", Administrator("first@acme.example"), null, ct);
        var right = await instance.Service.CompleteSetup(_log.Tokens.Single(), Administrator("first@acme.example"), null, ct);

        // Assert
        wrong.Error.Reason.Should().Be(FirstRunSetupFailure.InvalidToken);
        right.IsSuccess.Should().BeTrue(right.IsFailure ? right.Error.Message : null);
    }

    [Fact]
    public async Task CompleteSetup_KeepsTheToken_WhenTheAccountIsRefused()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await ResetToEmptyInstall(ct);
        await using var instance = Instance();
        await instance.Service.PrepareFirstRunSetup(ct);
        var token = _log.Tokens.Single();

        // Act
        var refused = await instance.Service.CompleteSetup(token, Administrator("first@acme.example", password: "weak"), null, ct);
        await using var retry = Instance();
        var accepted = await retry.Service.CompleteSetup(token, Administrator("first@acme.example"), null, ct);

        // Assert
        refused.Error.Reason.Should().Be(FirstRunSetupFailure.InvalidAccount);
        accepted.IsSuccess.Should().BeTrue(accepted.IsFailure ? accepted.Error.Message : null);
    }

    [Fact]
    public async Task CompleteSetup_ReissuesTheToken_WhenItHasExpired()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await ResetToEmptyInstall(ct);
        await using var instance = Instance();
        await instance.Service.PrepareFirstRunSetup(ct);
        var expired = _log.Tokens.Single();
        _clock.Advance(Duration.FromHours(25));

        // Act
        var refused = await instance.Service.CompleteSetup(expired, Administrator("first@acme.example"), null, ct);
        await using var other = Instance();
        var accepted = await other.Service.CompleteSetup(_log.Tokens.Last(), Administrator("first@acme.example"), null, ct);

        // Assert
        refused.Error.Reason.Should().Be(FirstRunSetupFailure.TokenReissued);
        _log.Tokens.Should().HaveCount(2).And.OnlyHaveUniqueItems();
        accepted.IsSuccess.Should().BeTrue(accepted.IsFailure ? accepted.Error.Message : null);
    }

    [Fact]
    public async Task CompleteSetup_CreatesOneAdministrator_FromConcurrentRequestsOnTwoInstances()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await ResetToEmptyInstall(ct);
        await using var first = Instance();
        await using var second = Instance();
        await first.Service.PrepareFirstRunSetup(ct);
        var token = _log.Tokens.Single();

        // Act
        var results = await Task.WhenAll(
            first.Service.CompleteSetup(token, Administrator("first@acme.example"), null, ct),
            second.Service.CompleteSetup(token, Administrator("second@acme.example"), null, ct));

        // Assert
        results.Should().ContainSingle(r => r.IsSuccess);
        results.Should().ContainSingle(r => r.IsFailure && r.Error.Reason == FirstRunSetupFailure.AlreadyCompleted);
        await using var context = _fixture.CreateContext();
        (await context.Users.CountAsync(ct)).Should().Be(1);
    }

    [Fact]
    public async Task CompleteSetup_TurnsOnOnlyTheChosenModules_AsTheNewAdministrator()
    {
        // Arrange — one module stored off, as startup leaves it, and one on that is not chosen
        var ct = TestContext.Current.CancellationToken;
        await ResetToEmptyInstall(ct);
        await StoreModules(productManagement: false, demandManagement: true, ct);
        await using var instance = Instance();
        await instance.Service.PrepareFirstRunSetup(ct);

        // Act
        var result = await instance.Service.CompleteSetup(
            _log.Tokens.Single(), Administrator("first@acme.example"), [Modules.Names.ProductManagement], ct);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error.Message : null);
        (await ModuleStates(ct)).Should().BeEquivalentTo(new Dictionary<string, bool>
        {
            [Modules.Names.ProductManagement] = true,
            [Modules.Names.DemandManagement] = false,
        });
        _featureFlagCache.Verify(c => c.InvalidateCache(), Times.Once);
        await using var context = _fixture.CreateContext();
        var turnedOn = await context.ActivityLogs.AsNoTracking().SingleAsync(
            a => a.AggregateId == ModuleSwitch.IdFor(Modules.Names.ProductManagement) && a.EventType == nameof(ModuleTurnedOnEvent), ct);
        turnedOn.UserId.Should().Be(result.Value);
    }

    [Fact]
    public async Task CompleteSetup_ChangesNoModule_WhenTheAccountIsRefused()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await ResetToEmptyInstall(ct);
        await StoreModules(productManagement: false, demandManagement: false, ct);
        await using var instance = Instance();
        await instance.Service.PrepareFirstRunSetup(ct);

        // Act
        var refused = await instance.Service.CompleteSetup(
            _log.Tokens.Single(), Administrator("first@acme.example", password: "weak"), [Modules.Names.ProductManagement], ct);

        // Assert
        refused.Error.Reason.Should().Be(FirstRunSetupFailure.InvalidAccount);
        (await ModuleStates(ct)).Values.Should().HaveCount(2).And.AllBeEquivalentTo(false);
        _featureFlagCache.Verify(c => c.InvalidateCache(), Times.Never);
    }

    [Fact]
    public async Task CompleteSetup_RefusesAnUnknownModule_AndKeepsTheTokenValid()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await ResetToEmptyInstall(ct);
        await using var instance = Instance();
        await instance.Service.PrepareFirstRunSetup(ct);
        var token = _log.Tokens.Single();

        // Act
        var refused = await instance.Service.CompleteSetup(token, Administrator("first@acme.example"), ["no-such-module"], ct);
        var accepted = await instance.Service.CompleteSetup(token, Administrator("first@acme.example"), [], ct);

        // Assert
        refused.Error.Reason.Should().Be(FirstRunSetupFailure.InvalidModules);
        accepted.IsSuccess.Should().BeTrue(accepted.IsFailure ? accepted.Error.Message : null);
    }

    [Fact]
    public async Task CompleteSetup_WaitsForTheSetupLock_WhileAnotherInstanceHoldsIt()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await ResetToEmptyInstall(ct);
        await using var instance = Instance();
        await instance.Service.PrepareFirstRunSetup(ct);
        await using var holder = _fixture.CreateContext();
        var held = await holder.BeginUnitOfWork(ct);
        await FirstRunSetupLock.Acquire(holder.Database, ct);

        // Act
        var setup = instance.Service.CompleteSetup(_log.Tokens.Single(), Administrator("first@acme.example"), null, ct);
        await Task.Delay(TimeSpan.FromSeconds(2), ct);
        var finishedWhileHeld = setup.IsCompleted;
        await held.DisposeAsync();
        var result = await setup;

        // Assert
        finishedWhileHeld.Should().BeFalse("setup must not decide while another instance holds the lock");
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error.Message : null);
    }

    [Fact]
    public async Task PrepareFirstRunSetup_LogsOneToken_WhenInstancesStartTogether()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await ResetToEmptyInstall(ct);
        var instances = Enumerable.Range(0, 3).Select(_ => Instance()).ToList();

        // Act
        await Task.WhenAll(instances.Select(i => i.Service.PrepareFirstRunSetup(ct)));

        // Assert
        _log.Tokens.Should().ContainSingle();
        await using var other = Instance();
        var result = await other.Service.CompleteSetup(_log.Tokens.Single(), Administrator("first@acme.example"), null, ct);
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error.Message : null);
        foreach (var instance in instances)
            await instance.DisposeAsync();
    }

    [Fact]
    public async Task CompleteSetup_DoesNotReplaceATokenAnotherInstanceReissued()
    {
        // Arrange — the second instance already holds the expired row when the first replaces it.
        var ct = TestContext.Current.CancellationToken;
        await ResetToEmptyInstall(ct);
        await using var first = Instance();
        await using var second = Instance();
        await first.Service.PrepareFirstRunSetup(ct);
        _clock.Advance(Duration.FromHours(25));
        await second.Db.BootstrapTokens.SingleAsync(ct);
        (await first.Service.CompleteSetup("probe", Administrator("first@acme.example"), null, ct)).Error.Reason
            .Should().Be(FirstRunSetupFailure.TokenReissued);
        var reissued = _log.Tokens.Last();

        // Act
        var probe = await second.Service.CompleteSetup("probe", Administrator("first@acme.example"), null, ct);
        var accepted = await second.Service.CompleteSetup(reissued, Administrator("first@acme.example"), null, ct);

        // Assert
        probe.Error.Reason.Should().Be(FirstRunSetupFailure.InvalidToken);
        _log.Tokens.Should().HaveCount(2);
        accepted.IsSuccess.Should().BeTrue(accepted.IsFailure ? accepted.Error.Message : null);
    }

    [Fact]
    public async Task CompleteSetup_LeavesNoUserAndKeepsTheToken_WhenAdminCannotBeGranted()
    {
        // Arrange — with the Admin role out of sight the grant throws after the account has been saved. Renamed rather
        // than deleted, so the role and its permissions come back intact for the rest of the collection.
        var ct = TestContext.Current.CancellationToken;
        await ResetToEmptyInstall(ct);
        await using var instance = Instance();
        await instance.Service.PrepareFirstRunSetup(ct);
        const string Hidden = "Admin-hidden-by-test";
        await RenameRole(ApplicationRoles.Admin, Hidden, ct);
        try
        {
            // Act
            var act = () => instance.Service.CompleteSetup(_log.Tokens.Single(), Administrator("first@acme.example"), null, ct);

            // Assert
            await act.Should().ThrowAsync<Exception>();
            await using var check = _fixture.CreateContext();
            (await check.Users.AnyAsync(ct)).Should().BeFalse("the account rolls back with the failed grant");
            (await check.BootstrapTokens.AnyAsync(ct)).Should().BeTrue();
        }
        finally
        {
            await RenameRole(Hidden, ApplicationRoles.Admin, CancellationToken.None);
        }
    }

    private async Task RenameRole(string from, string to, CancellationToken cancellationToken)
    {
        await using var context = _fixture.CreateContext();
        await context.Roles
            .Where(r => r.Name == from)
            .ExecuteUpdateAsync(set => set
                .SetProperty(r => r.Name, to)
                .SetProperty(r => r.NormalizedName, to.ToUpperInvariant()), cancellationToken);
    }

    [Fact]
    public async Task PrepareFirstRunSetup_RemovesAStoredToken_WhenATokenIsConfigured()
    {
        // Arrange — left by an earlier start without a configured token.
        var ct = TestContext.Current.CancellationToken;
        await ResetToEmptyInstall(ct);
        await using (var generated = Instance())
            await generated.Service.PrepareFirstRunSetup(ct);

        // Act
        await using var configured = Instance(ConfiguredToken);
        await configured.Service.PrepareFirstRunSetup(ct);

        // Assert
        await using var context = _fixture.CreateContext();
        (await context.BootstrapTokens.AnyAsync(ct)).Should().BeFalse();
    }

    [Fact]
    public async Task ConfiguredToken_IsAcceptedByEveryInstance_WithoutBeingStoredOrLogged()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await ResetToEmptyInstall(ct);
        await using (var first = Instance(ConfiguredToken))
            await first.Service.PrepareFirstRunSetup(ct);

        // Act
        await using var second = Instance(ConfiguredToken);
        var wrong = await second.Service.CompleteSetup("not-the-token", Administrator("first@acme.example"), null, ct);
        var right = await second.Service.CompleteSetup(ConfiguredToken, Administrator("first@acme.example"), null, ct);

        // Assert
        _log.Tokens.Should().BeEmpty();
        _log.Messages.Should().NotContain(m => m.Contains(ConfiguredToken));
        wrong.Error.Reason.Should().Be(FirstRunSetupFailure.InvalidToken);
        right.IsSuccess.Should().BeTrue(right.IsFailure ? right.Error.Message : null);
        await using var context = _fixture.CreateContext();
        (await context.BootstrapTokens.AnyAsync(ct)).Should().BeFalse();
    }

    [Fact]
    public async Task PrepareFirstRunSetup_RemovesAStoredToken_OnceAUserExists()
    {
        // Arrange — the harness's own first administrator, created without the token.
        var ct = TestContext.Current.CancellationToken;
        await ResetToEmptyInstall(ct);
        await using var instance = Instance();
        await instance.Service.PrepareFirstRunSetup(ct);
        (await instance.Users.CreateFirstAdministrator(Administrator("first@acme.example"), ct)).IsSuccess.Should().BeTrue();

        // Act
        await using var restarted = Instance();
        await restarted.Service.PrepareFirstRunSetup(ct);

        // Assert
        _log.Tokens.Should().ContainSingle();
        await using var context = _fixture.CreateContext();
        (await context.BootstrapTokens.AnyAsync(ct)).Should().BeFalse();
    }

    private async Task ResetToEmptyInstall(CancellationToken cancellationToken)
    {
        await _fixture.ResetIdentityData(cancellationToken);

        // Roles are seeded at startup, not by a migration, and first-run setup grants Admin.
        await using var context = _fixture.CreateContext();
        if (!await context.Roles.AnyAsync(r => r.Name == ApplicationRoles.Admin, cancellationToken))
        {
            context.Roles.Add(new ApplicationRole(ApplicationRoles.Admin) { NormalizedName = ApplicationRoles.Admin.ToUpperInvariant() });
            await context.SaveChangesAsync(cancellationToken);
        }
    }

    /// <summary>Stores both declared modules in the given states, with no history but that.</summary>
    private async Task StoreModules(bool productManagement, bool demandManagement, CancellationToken cancellationToken)
    {
        await using var context = _fixture.CreateContext();
        await context.ModuleSwitches.ExecuteDeleteAsync(cancellationToken);
        await context.ActivityLogs.Where(a => a.AggregateType == nameof(ModuleSwitch)).ExecuteDeleteAsync(cancellationToken);
        context.ModuleSwitches.Add(ModuleSwitch.Seed(Modules.ProductManagement, productManagement, EventActor.System, _clock.Now));
        context.ModuleSwitches.Add(ModuleSwitch.Seed(Modules.DemandManagement, demandManagement, EventActor.System, _clock.Now));
        await context.SaveChangesAsync(cancellationToken);
    }

    private async Task<Dictionary<string, bool>> ModuleStates(CancellationToken cancellationToken)
    {
        await using var context = _fixture.CreateContext();
        return await context.ModuleSwitches.AsNoTracking().ToDictionaryAsync(m => m.Name, m => m.IsEnabled, cancellationToken);
    }

    /// <summary>One instance of the API: a context and services of its own over the shared database.</summary>
    private ApiInstance Instance(string? configuredToken = null)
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

        // Nobody is signed in during first-run setup.
        var currentUser = new Mock<ICurrentUser>();
        currentUser.Setup(u => u.GetUserId()).Returns((string?)null);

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

        var service = new BootstrapTokenService(
            db,
            users,
            Options.Create(new BootstrapSettings { Token = configuredToken }),
            _clock,
            _featureFlagCache.Object,
            _log);

        return new ApiInstance(service, users, db, provider, scope);
    }

    private static CreateUserCommand Administrator(string email, string password = "Password123!") => new()
    {
        FirstName = "First",
        LastName = "Admin",
        Email = email,
        LoginProvider = LoginProviders.Wayd,
        Password = password,
        MustChangePassword = false,
    };

    private sealed class ApiInstance(BootstrapTokenService service, UserService users, WaydDbContext db, ServiceProvider provider, AsyncServiceScope scope) : IAsyncDisposable
    {
        public BootstrapTokenService Service { get; } = service;

        public UserService Users { get; } = users;

        public WaydDbContext Db { get; } = db;

        public async ValueTask DisposeAsync()
        {
            await scope.DisposeAsync();
            await provider.DisposeAsync();
        }
    }

    /// <summary>What the service wrote to the log, and the tokens among it, shared by every instance in a test.</summary>
    private sealed class TokenLog : ILogger<BootstrapTokenService>
    {
        private readonly List<string> _tokens = [];
        private readonly List<string> _messages = [];
        private readonly Lock _gate = new();

        public IReadOnlyList<string> Tokens { get { lock (_gate) return [.. _tokens]; } }

        public IReadOnlyList<string> Messages { get { lock (_gate) return [.. _messages]; } }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            lock (_gate)
            {
                _messages.Add(formatter(state, exception));
                if (state is IEnumerable<KeyValuePair<string, object?>> values
                    && values.FirstOrDefault(v => v.Key == "Token").Value is string token)
                {
                    _tokens.Add(token);
                }
            }
        }
    }
}
