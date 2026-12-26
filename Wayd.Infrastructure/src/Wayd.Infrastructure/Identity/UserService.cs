using CSharpFunctionalExtensions;
using Mapster;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Wayd.Common.Application.Identity;
using Wayd.Common.Application.Identity.Elevation;
using Wayd.Common.Application.Identity.OidcProviders;
using Wayd.Infrastructure.Auth.Local;

namespace Wayd.Infrastructure.Identity;

internal partial class UserService(
    ILogger<UserService> logger,
    SignInManager<ApplicationUser> signInManager,
    UserManager<ApplicationUser> userManager,
    RoleManager<ApplicationRole> roleManager,
    WaydDbContext db,
    IDispatcher dispatcher,
    IDateTimeProvider dateTimeProvider,
    ICurrentUser currentUser,
    IUserIdentityStore userIdentityStore,
    IOidcProviderRegistry oidcProviderRegistry,
    IRefreshTokenStore refreshTokenStore) : IUserService, IAccessElevationService
{
    private readonly ILogger<UserService> _logger = logger;
    private readonly SignInManager<ApplicationUser> _signInManager = signInManager;
    private readonly UserManager<ApplicationUser> _userManager = userManager;
    private readonly RoleManager<ApplicationRole> _roleManager = roleManager;
    private readonly WaydDbContext _db = db;
    private readonly IDispatcher _dispatcher = dispatcher;
    private readonly ICurrentUser _currentUser = currentUser;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;
    private readonly IUserIdentityStore _userIdentityStore = userIdentityStore;
    private readonly IOidcProviderRegistry _oidcProviderRegistry = oidcProviderRegistry;
    private readonly IRefreshTokenStore _refreshTokenStore = refreshTokenStore;

    public async Task<bool> ExistsWithNameAsync(string name)
    {
        return await _userManager.FindByNameAsync(name) is not null;
    }

    public async Task<bool> ExistsWithEmailAsync(string email, string? exceptId = null)
    {
        return await _userManager.FindByEmailAsync(email.Normalize()) is ApplicationUser user && !IsSameUserId(user.Id, exceptId);
    }

    public async Task<bool> ExistsWithPhoneNumberAsync(string phoneNumber, string? exceptId = null)
    {
        return await _userManager.Users.FirstOrDefaultAsync(x => x.PhoneNumber == phoneNumber) is ApplicationUser user && !IsSameUserId(user.Id, exceptId);
    }

    /// <summary>
    /// Whether two user ids name the same user, compared as the database compares them: without regard to case, so a
    /// request naming a user in another case is still recognised as that user.
    /// </summary>
    private static bool IsSameUserId(string id, string? other) => string.Equals(id, other, StringComparison.OrdinalIgnoreCase);

    public async Task<bool> ExistsWithEmployeeIdAsync(Guid employeeId, string? exceptId = null)
    {
        return await _userManager.Users
            .AnyAsync(u => u.EmployeeId == employeeId && u.Id != exceptId);
    }

    public async Task<Guid?> GetEmployeeIdAsync(string userId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(userId))
        {
            return null;
        }

        // Narrow projection: this runs on the per-request path behind ICurrentPrincipal.GetEmployeeId.
        // Users.Id is the primary key, so this is a point lookup covered by the clustered index.
        return await _userManager.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => u.EmployeeId)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<string>> GetUserIdsForEmployees(IReadOnlyCollection<Guid> employeeIds, CancellationToken cancellationToken)
    {
        if (employeeIds.Count == 0)
            return [];

        return await _userManager.Users
            .AsNoTracking()
            .Where(u => u.EmployeeId.HasValue && employeeIds.Contains(u.EmployeeId.Value))
            .Select(u => u.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<UserDetailsDto>> GetListAsync(CancellationToken cancellationToken)
    {
        // Stable, so an MCP caller's offset slices the same list on every call.
        return await _db.Users
            .OrderBy(u => u.LastName)
            .ThenBy(u => u.FirstName)
            .ThenBy(u => u.Id)
            .ProjectToType<UserDetailsDto>()
            .ToListAsync(cancellationToken);
    }

    public Task<int> GetCountAsync(CancellationToken cancellationToken) =>
        _userManager.Users.CountAsync(cancellationToken);

    public async Task<UserDetailsDto?> GetAsync(string userId, CancellationToken cancellationToken)
    {
        return await _db.Users
            .Where(u => u.Id == userId)
            .ProjectToType<UserDetailsDto>()
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<List<UserDetailsDto>> GetUsersWithRole(string roleId, CancellationToken cancellationToken)
    {
        return await _db.Users
            .Where(u => u.UserRoles.Any(ur => ur.RoleId == roleId))
            .ProjectToType<UserDetailsDto>()
            .ToListAsync(cancellationToken);
    }

    public Task<int> GetUsersWithRoleCount(string roleId, CancellationToken cancellationToken)
    {
        return _db.Users
            .Where(u => u.UserRoles.Any(ur => ur.RoleId == roleId))
            .CountAsync(cancellationToken);
    }

    public async Task<string?> GetEmailAsync(string userId)
    {
        var user = await _userManager.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == userId);

        if (user is null)
        {
            _logger.LogError("UserId {UserId} not found", userId);
            throw new NotFoundException("User Not Found.");
        }

        return user.Email;
    }

    public async Task<Result> ActivateUserAsync(ActivateUserCommand command, CancellationToken cancellationToken)
    {
        var user = await _userManager.Users.Where(u => u.Id == command.UserId).FirstOrDefaultAsync(cancellationToken);
        if (user is null)
            throw new NotFoundException("User Not Found.");

        if (user.IsActive)
            return Result.Failure("User is already active.");

        await EnsureMayManage(user, cancellationToken);

        user.Activate(CurrentActor(), _dateTimeProvider.Now);
        var result = await _userManager.UpdateAsync(user);
        if (!result.Succeeded)
            return Failed(user, result, "activate the user");

        _logger.LogInformation("User {UserId} activated.", command.UserId);
        return Result.Success();
    }

    public async Task<Result> DeactivateUserAsync(DeactivateUserCommand command, CancellationToken cancellationToken)
    {
        var user = await _userManager.Users.Where(u => u.Id == command.UserId).FirstOrDefaultAsync(cancellationToken);
        if (user is null)
            throw new NotFoundException("User Not Found.");

        if (!user.IsActive)
            return Result.Failure("User is already inactive.");

        if (user.Id == _currentUser.GetUserId())
            return Result.Failure("You cannot deactivate your own account.");

        await EnsureMayManage(user, cancellationToken);

        var administrators = await LoadAdministrators(cancellationToken);
        if (administrators.LosesTheLast(administrators.WithoutUser(user.Id)))
            return Result.Failure(Administrators.KeepOne);

        user.Deactivate(CurrentActor(), _dateTimeProvider.Now);
        IdentityResult result = IdentityResult.Success;
        await _userIdentityStore.ExecuteInTransaction(async ct =>
        {
            await _userIdentityStore.AcquireElevationLock(ct);
            result = await _userManager.UpdateAsync(user);
            if (result.Succeeded)
            {
                await _refreshTokenStore.RevokeAll(user.Id, UserRefreshTokenRevokeReasons.Deactivated, ct);
                await _userIdentityStore.EndElevation(user, CurrentActor(), _dateTimeProvider.Now, ct);
            }
        }, cancellationToken);
        if (!result.Succeeded)
            return Failed(user, result, "deactivate the user");

        _logger.LogInformation("User {UserId} deactivated.", command.UserId);
        return Result.Success();
    }

    public async Task<Result> CancelTenantMigration(string userId, CancellationToken cancellationToken)
    {
        var user = await _userManager.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null)
            throw new NotFoundException("User Not Found.");

        await EnsureMayManage(user, cancellationToken);

        if (user.PendingMigrationTenantId is null)
        {
            // Idempotent, so Cancel succeeds even when the migration has just completed.
            return Result.Success();
        }

        user.CancelTenantMigration(CurrentActor(), _dateTimeProvider.Now);
        var result = await _userManager.UpdateAsync(user);
        if (!result.Succeeded)
            return Failed(user, result, "cancel the tenant migration");

        _logger.LogInformation("Tenant migration canceled for user {UserId}.", user.Id);
        return Result.Success();
    }

    public async Task<Result> StageEntraSignInTenant(StageEntraSignInTenantCommand command, CancellationToken cancellationToken)
    {
        var user = await _userManager.Users.FirstOrDefaultAsync(u => u.Id == command.UserId, cancellationToken);
        if (user is null)
            throw new NotFoundException("User Not Found.");

        if (user.LoginProvider != LoginProviders.MicrosoftEntraId)
            return Result.Failure("Only Microsoft Entra ID users sign in from a tenant.");

        await EnsureMayManage(user, cancellationToken);

        // Someone already signs in with this account; pointing its next sign-in at another
        // tenant would hand it to whoever there matches the UPN.
        if (await _userIdentityStore.ExistsActive(user.Id, LoginProviders.MicrosoftEntraId, cancellationToken))
            return Result.Failure("This user already signs in with Microsoft Entra ID. Move them to another tenant with a tenant migration from the identity provider's page.");

        var tenant = await ResolveFirstSignInTenant(command.TenantId, cancellationToken);
        if (tenant.IsFailure)
            return Result.Failure(tenant.Error);

        user.StageTenantMigration(tenant.Value, CurrentActor(), _dateTimeProvider.Now);
        var result = await _userManager.UpdateAsync(user);
        if (!result.Succeeded)
            return Failed(user, result, "stage the sign-in tenant");

        _logger.LogInformation("Sign-in tenant {TenantId} staged for user {UserId}.", tenant.Value, user.Id);
        return Result.Success();
    }

    public async Task<Result<BulkTenantMigrationResult>> StageBulkTenantMigration(
        StageBulkTenantMigrationCommand command, CancellationToken cancellationToken)
    {
        var provider = await _db.OidcProviders
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == command.ProviderId, cancellationToken);
        if (provider is null)
            return Result.Failure<BulkTenantMigrationResult>("Provider not found.");

        if (provider.ProviderType != OidcProviderType.MicrosoftEntraId)
            return Result.Failure<BulkTenantMigrationResult>("Tenant migration is only available for Microsoft Entra ID providers.");

        // Both tenants must be in the provider's allowlist — a target the validator
        // can never accept at login would strand every staged user.
        var allowed = provider.AllowedTenantIds ?? [];
        if (!allowed.Contains(command.SourceTenantId, StringComparer.OrdinalIgnoreCase))
            return Result.Failure<BulkTenantMigrationResult>("Source tenant is not configured on this provider.");
        if (!allowed.Contains(command.TargetTenantId, StringComparer.OrdinalIgnoreCase))
            return Result.Failure<BulkTenantMigrationResult>("Target tenant is not configured on this provider.");

        // Snapshot of who actually sits on the source tenant right now, keyed by user.
        // Re-validating here (rather than trusting the client's userIds) closes the
        // TOCTOU gap between the candidate query and submit — a user may have signed
        // in, migrated, or had a migration staged in the interim.
        var requested = command.UserIds.Distinct().ToList();
        var onSourceTenantSet = (await _userIdentityStore.GetActiveUserIdsOnTenant(
            LoginProviders.MicrosoftEntraId, command.SourceTenantId, requested, cancellationToken)).ToHashSet();

        var users = await _userManager.Users
            .Where(u => requested.Contains(u.Id))
            .ToListAsync(cancellationToken);
        var usersById = users.ToDictionary(u => u.Id);

        var staged = new List<string>();
        var skipped = new List<SkippedUser>();
        var actor = CurrentActor();
        var now = _dateTimeProvider.Now;

        // One transaction for the whole batch: either every qualifying user is staged
        // or none are. A staging failure mid-loop must not leave a partial batch.
        await _userIdentityStore.ExecuteInTransaction(async ct =>
        {
            foreach (var userId in requested)
            {
                if (!usersById.TryGetValue(userId, out var user))
                {
                    skipped.Add(new SkippedUser(userId, "User not found."));
                    continue;
                }

                if (user.LoginProvider != LoginProviders.MicrosoftEntraId)
                {
                    skipped.Add(new SkippedUser(userId, "Not a Microsoft Entra ID user."));
                    continue;
                }

                // An expired migration is no longer in progress: staging the user again is how it is renewed.
                if (user.PendingMigrationTenantId is not null && StagedLinks.IsOpen(user.PendingMigrationStagedAt, now))
                {
                    skipped.Add(new SkippedUser(userId, "A migration is already in progress."));
                    continue;
                }

                if (!onSourceTenantSet.Contains(userId))
                {
                    skipped.Add(new SkippedUser(userId, "User is no longer on the source tenant."));
                    continue;
                }

                if (!await MayManage(user, ct))
                {
                    skipped.Add(new SkippedUser(userId, "User holds a privileged permission, which needs Manage Privileged Users."));
                    continue;
                }

                user.StageTenantMigration(command.TargetTenantId, actor, now);
                var updateResult = await _userManager.UpdateAsync(user);
                if (!updateResult.Succeeded)
                {
                    user.ClearDomainEvents();

                    // Throw to roll the whole batch back — a partial stage is worse than none.
                    _logger.LogError("Failed to stage tenant migration for user {UserId}: {Errors}",
                        userId, string.Join(", ", updateResult.Errors.Select(e => e.Description)));
                    throw new InternalServerException("Failed to stage the tenant migration. Nothing was staged.");
                }

                staged.Add(userId);
            }
        }, cancellationToken);

        _logger.LogInformation(
            "Bulk tenant migration staged for provider {ProviderId}: {StagedCount} staged, {SkippedCount} skipped (source {SourceTenant} → target {TargetTenant}).",
            command.ProviderId, staged.Count, skipped.Count, command.SourceTenantId, command.TargetTenantId);

        return Result.Success(new BulkTenantMigrationResult(staged, skipped));
    }

    public async Task<Result<IReadOnlyList<TenantMigrationCandidateDto>>> GetTenantMigrationCandidates(
        Guid providerId, string sourceTenantId, CancellationToken cancellationToken)
    {
        var provider = await _db.OidcProviders
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == providerId, cancellationToken);
        if (provider is null)
            return Result.Failure<IReadOnlyList<TenantMigrationCandidateDto>>("Provider not found.");

        if (provider.ProviderType != OidcProviderType.MicrosoftEntraId)
            return Result.Failure<IReadOnlyList<TenantMigrationCandidateDto>>("Tenant migration is only available for Microsoft Entra ID providers.");

        // Source must be a tenant this provider actually accepts — keeps the candidate
        // query consistent with StageBulkTenantMigration, which allowlists both tenants.
        if (!(provider.AllowedTenantIds ?? []).Contains(sourceTenantId, StringComparer.OrdinalIgnoreCase))
            return Result.Failure<IReadOnlyList<TenantMigrationCandidateDto>>("Source tenant is not configured on this provider.");

        // Users with an active Entra identity on the source tenant and no open pending migration (an expired one
        // is staged again from here). Joining through UserIdentities scopes to "currently on this tenant", so a
        // pre-provisioned user with no active identity drops out.
        var openSince = _dateTimeProvider.Now - StagedLinks.Lifetime;
        var candidates = await _db.UserIdentities
            .AsNoTracking()
            .Where(ui => ui.IsActive
                && ui.Provider == LoginProviders.MicrosoftEntraId
                && ui.ProviderTenantId == sourceTenantId)
            .Join(
                _db.Users.Where(u => u.PendingMigrationTenantId == null || !(u.PendingMigrationStagedAt >= openSince)),
                ui => ui.UserId,
                u => u.Id,
                (ui, u) => new TenantMigrationCandidateDto
                {
                    UserId = u.Id,
                    UserName = u.UserName,
                    Email = u.Email,
                    FirstName = u.FirstName,
                    LastName = u.LastName,
                    IsActive = u.IsActive,
                })
            .OrderBy(c => c.UserName)
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<TenantMigrationCandidateDto>>(candidates);
    }

    public async Task<Result<IReadOnlyList<PendingTenantMigrationDto>>> GetPendingTenantMigrations(
        Guid providerId, CancellationToken cancellationToken)
    {
        var provider = await _db.OidcProviders
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == providerId, cancellationToken);
        if (provider is null)
            return Result.Failure<IReadOnlyList<PendingTenantMigrationDto>>("Provider not found.");

        if (provider.ProviderType != OidcProviderType.MicrosoftEntraId)
            return Result.Failure<IReadOnlyList<PendingTenantMigrationDto>>("Tenant migration is only available for Microsoft Entra ID providers.");

        // Users on this Entra provider with a staged tenant migration. The current
        // (source) tenant comes from the active identity row; correlated subquery so
        // a user with no active row still shows (source null) rather than disappearing.
        var pending = await _db.Users
            .Where(u => u.LoginProvider == LoginProviders.MicrosoftEntraId
                && u.PendingMigrationTenantId != null)
            .Select(u => new PendingTenantMigrationDto
            {
                UserId = u.Id,
                UserName = u.UserName,
                Email = u.Email,
                SourceTenantId = _db.UserIdentities
                    .Where(ui => ui.IsActive
                        && ui.UserId == u.Id
                        && ui.Provider == LoginProviders.MicrosoftEntraId)
                    .Select(ui => ui.ProviderTenantId)
                    .FirstOrDefault(),
                TargetTenantId = u.PendingMigrationTenantId!,
                StagedAt = u.PendingMigrationStagedAt,
            })
            .OrderBy(p => p.UserName)
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<PendingTenantMigrationDto>>(pending);
    }

    public async Task<Result> StageProviderMigration(StageProviderMigrationCommand command, CancellationToken cancellationToken)
    {
        var user = await _userManager.Users.FirstOrDefaultAsync(u => u.Id == command.UserId, cancellationToken);
        if (user is null)
            throw new NotFoundException("User Not Found.");

        await EnsureMayManage(user, cancellationToken);

        // Can't migrate to the same provider — that's a tenant migration (or a no-op)
        if (string.Equals(user.LoginProvider, command.TargetProviderId, StringComparison.OrdinalIgnoreCase))
            return Result.Failure("Target provider is the same as the user's current provider.");

        // Target provider must be a known, enabled OIDC provider
        var targetProvider = await _oidcProviderRegistry.GetByName(command.TargetProviderId, cancellationToken);
        if (targetProvider is null)
            return Result.Failure($"Provider '{command.TargetProviderId}' does not exist.");
        if (!targetProvider.IsEnabled)
            return Result.Failure($"Provider '{command.TargetProviderId}' is disabled.");

        if (!await _userIdentityStore.ExistsActive(user.Id, user.LoginProvider, cancellationToken))
            return Result.Failure("User has no active identity to migrate.");

        // Last-write-wins semantics match the tenant migration pattern.
        // The stored name, not the request's spelling: the lookup ignores case, and the sign-in matches it exactly.
        user.StageProviderMigration(targetProvider.Name, CurrentActor(), _dateTimeProvider.Now);
        var result = await _userManager.UpdateAsync(user);
        if (!result.Succeeded)
            return Failed(user, result, "stage the provider migration");

        _logger.LogInformation(
            "Provider migration staged for user {UserId}: target provider {ProviderId}.",
            user.Id, command.TargetProviderId);
        return Result.Success();
    }

    public async Task<Result> CancelProviderMigration(string userId, CancellationToken cancellationToken)
    {
        var user = await _userManager.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null)
            throw new NotFoundException("User Not Found.");

        await EnsureMayManage(user, cancellationToken);

        if (user.PendingMigrationProviderId is null)
        {
            // Idempotent: same semantics as CancelTenantMigration
            return Result.Success();
        }

        user.CancelProviderMigration(CurrentActor(), _dateTimeProvider.Now);
        var result = await _userManager.UpdateAsync(user);
        if (!result.Succeeded)
            return Failed(user, result, "cancel the provider migration");

        _logger.LogInformation("Provider migration canceled for user {UserId}.", userId);
        return Result.Success();
    }

    public async Task<Result> ConvertToLocalAccount(ConvertToLocalAccountCommand command, CancellationToken cancellationToken)
    {
        var user = await _userManager.Users.FirstOrDefaultAsync(u => u.Id == command.UserId, cancellationToken);
        if (user is null)
            throw new NotFoundException("User Not Found.");

        if (user.LoginProvider == LoginProviders.Wayd)
            return Result.Failure("User is already a local account.");

        await EnsureMayManage(user, cancellationToken);

        // Validate the password before entering the transaction so a bad password
        // returns a clean Result.Failure without touching the database.
        foreach (var validator in _userManager.PasswordValidators)
        {
            var validationResult = await validator.ValidateAsync(_userManager, user, command.NewPassword);
            if (!validationResult.Succeeded)
            {
                var errors = string.Join(", ", validationResult.Errors.Select(e => e.Description));
                return Result.Failure(errors);
            }
        }

        // Run deactivate + add local identity + set password + update user in one
        // transaction. Any failure rolls back all steps — without this we could
        // deactivate the OIDC identity then fail to set the password, locking the
        // user out of both paths.
        await _userIdentityStore.ExecuteInTransaction(async ct =>
        {
            await _userIdentityStore.DeactivateAllActive(
                user.Id, _dateTimeProvider.Now, UserIdentityUnlinkReasons.ProviderRelinked, ct);

            await _userIdentityStore.Add(new UserIdentity
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                Provider = LoginProviders.Wayd,
                ProviderTenantId = null,
                ProviderSubject = user.Id,
                IsActive = true,
                LinkedAt = _dateTimeProvider.Now,
            }, ct);

            // Reset any existing password hash before setting the new one so
            // this works regardless of whether the user previously had a password
            // (e.g. was on Wayd, migrated to OIDC, now converting back).
            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            var passwordResult = await _userManager.ResetPasswordAsync(user, token, command.NewPassword);
            if (!passwordResult.Succeeded)
            {
                // Identity's descriptions here are its password rules, written to be shown to whoever chose the password.
                var errors = string.Join(", ", passwordResult.Errors.Select(e => e.Description));
                throw new InternalServerException($"Failed to set the password: {errors}");
            }

            user.ConvertToLocalAccount(CurrentActor(), _dateTimeProvider.Now);
            var updateResult = await _userManager.UpdateAsync(user);
            if (!updateResult.Succeeded)
            {
                user.ClearDomainEvents();
                _logger.LogError("Failed to update user {UserId} during local conversion: {Errors}",
                    user.Id, string.Join(", ", updateResult.Errors.Select(e => e.Description)));
                throw new InternalServerException("Failed to convert the user to a local account.");
            }

            await _refreshTokenStore.RevokeAll(user.Id, UserRefreshTokenRevokeReasons.SignInChanged, ct);
        }, cancellationToken);

        _logger.LogInformation(
            "User {UserId} converted from {Provider} to a local account.",
            user.Id, user.LoginProvider);
        return Result.Success();
    }

    // First-run setup creates the first account before anyone can sign in, so there is no user to attribute it to.
    private EventActor CurrentActor() =>
        _currentUser.GetUserId() is { Length: > 0 } userId ? EventActor.User(userId) : EventActor.Anonymous;

    /// <summary>
    /// Fails a change whose <see cref="UserManager{TUser}"/> call did not save. The events raised for it describe
    /// a change that never happened, and left on the user the next save in the scope would record them.
    /// </summary>
    private Result Failed(ApplicationUser user, IdentityResult result, string operation)
    {
        user.ClearDomainEvents();

        var errors = string.Join(", ", result.Errors.Select(e => e.Description));
        _logger.LogError("Failed to {Operation} for user {UserId}: {Errors}", operation, user.Id, errors);
        return Result.Failure(errors);
    }

    public async Task<List<UserIdentityDto>> GetIdentityHistory(string userId, CancellationToken cancellationToken)
    {
        var userExists = await _userManager.Users.AnyAsync(u => u.Id == userId, cancellationToken);
        if (!userExists)
            throw new NotFoundException("User Not Found.");

        return await _db.UserIdentities
            .Where(ui => ui.UserId == userId)
            .OrderByDescending(ui => ui.IsActive)
            .ThenByDescending(ui => ui.LinkedAt)
            .ProjectToType<UserIdentityDto>()
            .ToListAsync(cancellationToken);
    }
}