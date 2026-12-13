using System.Security.Cryptography;
using System.Text;
using CSharpFunctionalExtensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NodaTime;
using Wayd.Common.Application.FeatureManagement;
using Wayd.Common.Application.Identity.Bootstrap;
using Wayd.Common.Domain.ModuleManagement;

namespace Wayd.Infrastructure.Auth.Bootstrap;

/// <summary>
/// Issues the first-run setup token and exchanges it for the first administrator. A generated token is stored only as
/// a hash in <see cref="BootstrapToken"/>, so every instance accepts the same one and a restart or a scale from zero
/// keeps it; a configured token (<see cref="BootstrapSettings.Token"/>) is never stored or logged.
/// </summary>
/// <remarks>
/// A generated token is written to the log once, by the instance that issued it, and may be captured by any configured
/// log sink (Seq, Application Insights). Every decision that rests on "no user exists yet" is made under
/// <see cref="FirstRunSetupLock"/>.
/// </remarks>
internal sealed class BootstrapTokenService(
    WaydDbContext db,
    IUserService userService,
    IOptions<BootstrapSettings> settings,
    IDateTimeProvider dateTimeProvider,
    IFeatureFlagCacheInvalidator featureFlagCache,
    ILogger<BootstrapTokenService> logger) : IBootstrapTokenService
{
    private readonly WaydDbContext _db = db;
    private readonly IUserService _userService = userService;
    private readonly BootstrapSettings _settings = settings.Value;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;
    private readonly IFeatureFlagCacheInvalidator _featureFlagCache = featureFlagCache;
    private readonly ILogger<BootstrapTokenService> _logger = logger;

    private static readonly FirstRunSetupError AlreadyCompleted =
        new(FirstRunSetupFailure.AlreadyCompleted, "Setup has already been completed.");

    private static readonly FirstRunSetupError InvalidToken =
        new(FirstRunSetupFailure.InvalidToken, "Invalid setup token.");

    private static readonly FirstRunSetupError TokenReissued =
        new(FirstRunSetupFailure.TokenReissued, "The setup token has expired. A new one has been written to the server log.");

    public async Task<Result<string, FirstRunSetupError>> CompleteSetup(string token, CreateUserCommand command, IReadOnlyCollection<string>? modules, CancellationToken cancellationToken)
    {
        // Answered without the lock once setup is over, which is every request after the first administrator.
        // Before that, the check is repeated under the lock, where it decides.
        if (await _db.Users.AnyAsync(cancellationToken))
            return AlreadyCompleted;

        if (modules is not null)
        {
            var together = ModuleRequirements.CanBeOnTogether(modules);
            if (together.IsFailure)
                return new FirstRunSetupError(FirstRunSetupFailure.InvalidModules, together.Error);
        }


        var submittedHash = Hash((token ?? string.Empty).Trim());

        // Leaving the block without committing rolls back, taking any account created in it with it.
        await using (var unitOfWork = await _db.BeginUnitOfWork(cancellationToken))
        {
            await FirstRunSetupLock.Acquire(_db.Database, cancellationToken);

            if (await _db.Users.AnyAsync(cancellationToken))
                return AlreadyCompleted;

            BootstrapToken? stored = null;
            var configured = _settings.ConfiguredToken;
            if (configured is not null)
            {
                if (!HashesMatch(submittedHash, Hash(configured)))
                    return InvalidToken;
            }
            else
            {
                stored = await LoadStoredToken(cancellationToken);
                if (stored is not null && stored.ExpiresAt > _dateTimeProvider.Now)
                {
                    if (!HashesMatch(submittedHash, stored.TokenHash))
                        return InvalidToken;
                }
                else
                {
                    stored = null;
                }
            }

            if (configured is not null || stored is not null)
            {
                var created = await _userService.CreateFirstAdministrator(command, cancellationToken);
                if (created.IsFailure)
                    return new FirstRunSetupError(FirstRunSetupFailure.InvalidAccount, created.Error);

                if (modules is not null)
                    await ApplyModuleChoice(modules, EventActor.User(created.Value), cancellationToken);

                if (stored is not null)
                {
                    _db.BootstrapTokens.Remove(stored);
                    await _db.SaveChangesAsync(cancellationToken);
                }

                await unitOfWork.CommitAsync(cancellationToken);
                if (modules is not null)
                    _featureFlagCache.InvalidateCache();

                return created.Value;
            }
        }

        // The stored token has expired or is missing. Anyone may cause a new one to be written to the log, which only
        // someone who can read the log can use, so a lost token needs no restart.
        await IssueToken(cancellationToken);
        return TokenReissued;
    }

    /// <summary>
    /// Run at startup: issues and logs a token when the install has no users and none is configured or still valid.
    /// Removes a stored token once a user exists, and whenever a token is configured, since it is then never read.
    /// </summary>
    internal async Task PrepareFirstRunSetup(CancellationToken cancellationToken)
    {
        if (_settings.ConfiguredToken is null)
        {
            await IssueToken(cancellationToken);
            return;
        }

        var stored = await LoadStoredToken(cancellationToken);
        if (stored is not null)
        {
            _db.BootstrapTokens.Remove(stored);
            await _db.SaveChangesAsync(cancellationToken);
        }

        if (!await _db.Users.AnyAsync(cancellationToken))
            _logger.LogWarning("No users exist. First-run setup at <your-app-url>/setup accepts the token configured in Bootstrap:Token.");
    }

    /// <summary>
    /// Stores and logs a new token unless a user exists or a valid one is already stored, in which case it was logged
    /// when it was issued and cannot be shown again.
    /// </summary>
    private async Task IssueToken(CancellationToken cancellationToken)
    {
        string token;
        Instant expiresAt;

        await using (var unitOfWork = await _db.BeginUnitOfWork(cancellationToken))
        {
            await FirstRunSetupLock.Acquire(_db.Database, cancellationToken);

            var stored = await LoadStoredToken(cancellationToken);
            var now = _dateTimeProvider.Now;

            if (await _db.Users.AnyAsync(cancellationToken))
            {
                if (stored is not null)
                {
                    _db.BootstrapTokens.Remove(stored);
                    await _db.SaveChangesAsync(cancellationToken);
                    await unitOfWork.CommitAsync(cancellationToken);
                }

                return;
            }

            if (stored is not null && stored.ExpiresAt > now)
            {
                _logger.LogWarning(
                    "No users exist. First-run setup at <your-app-url>/setup accepts the token written to the log at {IssuedAt}, until {ExpiresAt}.",
                    stored.CreatedAt, stored.ExpiresAt);
                return;
            }

            token = Generate();
            expiresAt = now + Duration.FromHours(_settings.TokenLifetimeHours);

            if (stored is null)
            {
                stored = new BootstrapToken { Id = BootstrapToken.SingletonId };
                _db.BootstrapTokens.Add(stored);
            }

            stored.TokenHash = Hash(token);
            stored.CreatedAt = now;
            stored.ExpiresAt = expiresAt;

            await _db.SaveChangesAsync(cancellationToken);
            await unitOfWork.CommitAsync(cancellationToken);
        }

        // Only after the commit: a token logged for a transaction that rolled back would never be accepted.
        _logger.LogWarning(
            """

            ============================================================
             WAYD FIRST-RUN SETUP
            ============================================================
             No users exist. Use the token below to create the first
             admin account.

             UI:    <your-app-url>/setup
             API:   POST /api/auth/setup

             Token: {Token}

             Every instance accepts this token until {ExpiresAt}.
             It is shown only here and is not shown again.
            ============================================================
            """,
            token, expiresAt);
    }

    /// <summary>
    /// Turns on exactly the modules in <paramref name="modules"/>, already checked to be possible together, and turns
    /// every other module off, seeding a switch the startup seeder has not stored yet. Saved with the first
    /// administrator, so a refused setup changes no module.
    /// </summary>
    private async Task ApplyModuleChoice(IReadOnlyCollection<string> modules, EventActor actor, CancellationToken cancellationToken)
    {
        var chosen = modules.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var switches = await _db.ModuleSwitches.ToListAsync(cancellationToken);
        var timestamp = _dateTimeProvider.Now;

        foreach (var module in Modules.All)
        {
            var isEnabled = chosen.Contains(module.Name);
            var moduleSwitch = switches.FirstOrDefault(s => string.Equals(s.Name, module.Name, StringComparison.OrdinalIgnoreCase));
            if (moduleSwitch is null)
                _db.ModuleSwitches.Add(ModuleSwitch.Seed(module, isEnabled, actor, timestamp));
            else if (isEnabled)
                moduleSwitch.TurnOn(actor, timestamp);
            else
                moduleSwitch.TurnOff(actor, timestamp);
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>The stored token as the database holds it now.</summary>
    /// <remarks>
    /// A query hands back an entity the context already tracks without refreshing it, so a copy loaded before another
    /// instance reissued the token would still read as expired, and a second token would overwrite the first.
    /// </remarks>
    private async Task<BootstrapToken?> LoadStoredToken(CancellationToken cancellationToken)
    {
        foreach (var entry in _db.ChangeTracker.Entries<BootstrapToken>().ToList())
            entry.State = EntityState.Detached;

        return await _db.BootstrapTokens.SingleOrDefaultAsync(cancellationToken);
    }

    private static string Generate() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    // A 256-bit random token needs no salt or slow hash: there is nothing to guess from its hash.
    private static string Hash(string token) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private static bool HashesMatch(string left, string right) =>
        CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(left), Encoding.ASCII.GetBytes(right));
}
