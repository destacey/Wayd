using System.Security.Claims;
using CSharpFunctionalExtensions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Identity.Web;
using Wayd.Common.Application.Employees.Queries;
using Wayd.Common.Application.Identity;
using Wayd.Common.Application.Identity.OidcProviders;
using Wayd.Common.Extensions;
using Wayd.Infrastructure.Auth.Local;
using NotFoundException = Wayd.Common.Application.Exceptions.NotFoundException;

namespace Wayd.Infrastructure.Identity;

internal partial class UserService
{
    /// <summary>
    /// Used when authenticating with Microsoft Entra ID.
    ///
    /// Resolves the user via the <c>UserIdentity</c> table, keyed by
    /// (Provider, ProviderTenantId, ProviderSubject) = (MicrosoftEntraId, tid, oid).
    /// If no active identity matches and exactly one identity matches (MicrosoftEntraId, NULL, oid),
    /// that row's ProviderTenantId is populated from the token — the one-time upgrade
    /// path for users backfilled before tenant was persisted.
    /// If still no match and a user has a staged tenant migration whose target matches
    /// the token's tenant, that user's active identity is rebound to (tid, oid) inside
    /// a transaction (see <see cref="TryApplyPendingTenantMigration"/>). Failing that,
    /// a user (local or on another provider) may have a staged <b>provider</b> migration
    /// targeting Entra, rebound the same way (see <see cref="TryApplyPendingProviderMigration"/>).
    /// If still no match, the user is created and a new UserIdentity row is inserted —
    /// unless an existing account matches on display name or UPN/email, which is denied
    /// rather than linked. Those are mutable directory attributes and are not proof of
    /// account ownership; adopting an existing account requires an admin-staged migration.
    /// </summary>
    public async Task<(string Id, string? EmployeeId)> GetOrCreateFromPrincipalAsync(ClaimsPrincipal principal)
    {
        string? objectId = principal.GetObjectId();
        if (string.IsNullOrWhiteSpace(objectId))
        {
            _logger.LogError("Invalid principal objectId");
            throw new InternalServerException("Invalid objectId");
        }

        string? tenantId = principal.GetTenantId();
        if (string.IsNullOrWhiteSpace(tenantId))
        {
            _logger.LogError("Invalid principal tenantId");
            throw new InternalServerException("Invalid tenantId");
        }

        // The signed-in-token identifier we trust for matching a staged migration.
        // Null means no migration rebind will be attempted. See ResolveEntraMigrationIdentifier
        // for why this isn't a single claim lookup.
        //
        // An explicitly unverified address is suppressed here rather than at the point
        // of use: both staged-migration rebinds match on this value, and both run
        // *before* the email_verified deny in CreateOrUpdateFromPrincipalAsync, so
        // leaving it set would let an unverified token adopt a staged migration without
        // ever reaching that deny.
        string? upn = IsEmailExplicitlyUnverified(principal) ? null : ResolveEntraMigrationIdentifier(principal);

        // Diagnostic for the tenant-migration failure: trace the resolved key inputs
        // and which identifier claims are present before identity resolution runs.
        // Guard the level check so the claims enumeration/Join only runs when enabled.
        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation(
                "Resolving Entra principal: TenantId={TenantId}, ObjectId={ObjectId}, UpnResolved={UpnResolved}. Identifier claims present: [{IdentifierClaims}].",
                tenantId,
                objectId,
                !string.IsNullOrWhiteSpace(upn),
                string.Join(", ", principal.Claims
                    .Where(c => c.Type is "upn" or ClaimTypes.Upn or "preferred_username" or "email" or ClaimTypes.Email or "name")
                    .Select(c => c.Type)
                    .Distinct()));
        }

        // The Entra provider's UserIdentity.Provider key is the well-known constant,
        // which is also its OidcProvider.Name. Load its registration policy so the
        // create path can honor the admin's auto-registration / employee-record /
        // default-role settings. First-user bootstrap ignores the policy entirely
        // (see below) — a fresh install must always be able to create its admin.
        var policy = await ResolveRegistrationPolicy(LoginProviders.MicrosoftEntraId);

        // A role is granted only with the account it is created for: an existing user whose roles an administrator
        // removed keeps none, rather than regaining the default role on their next sign-in.
        var user = await ResolveUserByEntraIdentityAsync(tenantId, objectId, upn)
            ?? await CreateOrUpdateFromPrincipalAsync(principal, policy);

        return (user.Id, user.EmployeeId?.ToString());
    }

    /// <summary>
    /// Resolves the human identifier (UPN/email) Wayd keys an Entra user on, from a
    /// validated principal. The token validator keeps short JWT claim names
    /// (<c>MapInboundClaims = false</c>), so the raw <c>upn</c> claim is NOT surfaced
    /// under the <see cref="ClaimTypes.Upn"/> schema URI — both names are checked.
    /// Tries, in order:
    ///   1. <c>upn</c> — raw claim name and the <see cref="ClaimTypes.Upn"/> schema URI,
    ///      covering whichever name mapping produced.
    ///   2. <c>preferred_username</c> — the OIDC v2 standard claim. Entra reliably emits
    ///      it (it's what <c>GetDisplayName()</c> resolves the username from too) and it
    ///      is frequently the only usable identifier on a token from a tenant a user was
    ///      migrated into — guest/B2B-shaped identities often carry no <c>upn</c>.
    ///   3. <c>email</c> — raw claim name and the <see cref="ClaimTypes.Email"/> schema URI.
    /// Without these fallbacks a staged tenant migration never rebinds and the create
    /// path throws "Username or Email not valid".
    /// </summary>
    private static string? ResolveEntraUpn(ClaimsPrincipal principal) =>
        ResolveEntraMigrationIdentifier(principal)
        ?? principal.FindFirstValue("email")
        ?? principal.FindFirstValue(ClaimTypes.Email);

    /// <summary>
    /// The identifier a staged Entra link is matched on: <c>upn</c>, then <c>preferred_username</c>, never
    /// <c>email</c>. The tenant vouches for the sign-in names; <c>email</c> is a directory attribute a user or guest
    /// inviter can often set to anything, so matching on it would let one account adopt another's staged link.
    /// </summary>
    private static string? ResolveEntraMigrationIdentifier(ClaimsPrincipal principal) =>
        principal.FindFirstValue("upn")
        ?? principal.FindFirstValue(ClaimTypes.Upn)
        ?? principal.FindFirstValue("preferred_username");

    /// <summary>
    /// True only when the token carries <c>email_verified=true</c>: what a generic OIDC provider must say before its
    /// address may match a staged link. A provider that omits the claim makes no promise about the address.
    /// </summary>
    private static bool IsEmailVerified(ClaimsPrincipal principal) =>
        principal.FindFirstValue("email_verified") is { } claim
        && claim.Equals("true", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// True only when the token carries <c>email_verified=false</c>. Some providers issue
    /// tokens with an address the user has not confirmed; treating one as a trusted account
    /// binding would let an attacker register with someone else's email and take over an
    /// account or a staged migration. An absent claim is <b>not</b> unverified — well-behaved
    /// providers that always verify simply omit it.
    /// </summary>
    private static bool IsEmailExplicitlyUnverified(ClaimsPrincipal principal) =>
        principal.FindFirstValue("email_verified") is { } claim
        && claim.Equals("false", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Resolves the provider's <see cref="RegistrationPolicy"/> from the registry.
    /// A missing row is treated as a disabled policy: the token was already
    /// validated against a configured provider, so a cache miss here is effectively
    /// impossible, and denying is the safe default if it ever occurs.
    /// </summary>
    private async Task<RegistrationPolicy> ResolveRegistrationPolicy(string providerName)
    {
        var provider = await _oidcProviderRegistry.GetByName(providerName, CancellationToken.None);
        return provider?.RegistrationPolicy ?? RegistrationPolicy.Disabled();
    }

    /// <summary>
    /// Resolves the role name to assign to an auto-created user. An enabled policy
    /// always names a role (it's required), so this looks it up directly. The FK on
    /// <c>DefaultRoleId</c> plus the delete guard in <c>RoleService.Delete</c> keep the
    /// reference valid, so a missing role here is an invariant violation — there is no
    /// fallback. Auto-registration cannot proceed without a valid configured role, so
    /// this throws rather than inventing one.
    /// </summary>
    private async Task<string> ResolveDefaultRoleName(RegistrationPolicy policy)
    {
        var roleId = policy.DefaultRoleId
            ?? throw new InvalidOperationException("Enabled registration policy is missing its default role.");

        var role = await _roleManager.FindByIdAsync(roleId);
        if (role?.Name is null)
        {
            _logger.LogError(
                "Default role {RoleId} configured for auto-registration no longer exists; cannot provision user.",
                roleId);
            throw new InternalServerException("The configured registration role no longer exists. Contact an administrator.");
        }

        // The provider commands and role permission updates both refuse this; a row written before they did, or by
        // hand, is caught here, before anyone is given administration by signing in.
        var permissions = (await _roleManager.GetClaimsAsync(role) ?? [])
            .Where(c => c.Type == ApplicationClaims.Permission)
            .Select(c => c.Value);
        if (!DefaultRoleRules.MayBeDefault(role.Name, permissions))
        {
            _logger.LogError(
                "Default role {RoleId} configured for auto-registration is built in or grants a privileged permission; cannot provision user.",
                roleId);
            throw new ForbiddenException("Registration is unavailable for this identity provider. Contact an administrator.");
        }

        return role.Name;
    }

    /// <summary>
    /// The first registration gate for a user who is not the first: the provider must allow auto-registration.
    /// The first user bypasses it, so a fresh install can always create its administrator.
    /// </summary>
    /// <exception cref="ForbiddenException">Auto-registration is disabled for the provider.</exception>
    private void EnsureAutoRegistration(RegistrationPolicy policy, string username, string email)
    {
        if (policy.AllowAutoRegistration)
            return;

        _logger.LogWarning("Registration denied for user {Username} (Email: {Email}). Auto-registration is disabled for this provider.",
            username, email);
        throw new ForbiddenException("Registration is disabled for this identity provider. Contact an administrator.");
    }

    /// <summary>
    /// The second registration gate for a user who is not the first, checked after <see cref="EnsureAutoRegistration"/>:
    /// when the policy requires it, the user must match an employee record. The first user bypasses it.
    /// </summary>
    /// <exception cref="ForbiddenException">The policy requires an employee record and none matched.</exception>
    private void EnsureEmployeeRecord(RegistrationPolicy policy, Guid? employeeId, string username, string email)
    {
        // RequireEmployeeRecord is null only on a disabled policy, which EnsureAutoRegistration has rejected, so
        // `== true` means "auto-registration on and the employee gate is set".
        if (employeeId.HasValue || policy.RequireEmployeeRecord != true)
            return;

        _logger.LogWarning("Registration denied for user {Username} (Email: {Email}). No matching employee record found.",
            username, email);
        throw new ForbiddenException("Registration is restricted to users with an employee record in Wayd.");
    }

    private async Task<ApplicationUser?> ResolveUserByEntraIdentityAsync(string tenantId, string objectId, string? upn)
    {
        var identity = await _userIdentityStore.FindActive(LoginProviders.MicrosoftEntraId, tenantId, objectId);
        if (identity is not null)
        {
            _logger.LogInformation(
                "Entra identity resolved by active (tenant, subject) for ObjectId {ObjectId} on tenant {TenantId}.",
                objectId, tenantId);
            return identity.User;
        }

        _logger.LogInformation(
            "No active Entra identity for (tenant {TenantId}, subject {ObjectId}); checking NULL-tenant backfill and pending migration.",
            tenantId, objectId);

        // One-time upgrade path: rows backfilled from ApplicationUser.ObjectId have
        // ProviderTenantId = NULL. On the user's next login, populate tenant from the
        // token. If more than one such row matches the subject (extremely unlikely
        // oid collision across tenants), bail out — do not auto-link.
        var pending = await _userIdentityStore.FindActiveByNullTenant(LoginProviders.MicrosoftEntraId, objectId);

        if (pending.Count > 1)
        {
            _logger.LogError(
                "Ambiguous tenant upgrade for Entra subject {ObjectId}: {Count} active rows with NULL tenant. Manual resolution required.",
                objectId, pending.Count);
            throw new InternalServerException("Identity resolution ambiguous. Contact an administrator.");
        }

        if (pending.Count == 1)
        {
            var row = pending[0];

            // Conditional UPDATE guards against a concurrent login racing us. If another
            // login populated the tenant first, TryPopulateTenant returns false and we
            // re-resolve — the other login may have set a tenant that matches ours (fine,
            // both users converge on the same row) or a different one (our token has no
            // matching active row, so we fall into the create path).
            var won = await _userIdentityStore.TryPopulateTenant(row.Id, tenantId);
            if (!won)
            {
                _logger.LogInformation(
                    "Tenant upgrade for Entra subject {ObjectId} lost the race to a concurrent login; re-resolving.",
                    objectId);
                return await _userIdentityStore.FindActive(LoginProviders.MicrosoftEntraId, tenantId, objectId)
                    is { } winnerIdentity
                    ? winnerIdentity.User
                    : null;
            }

            return row.User;
        }

        // No active identity for (tid, oid) and no NULL-tenant backfill row to upgrade.
        // Last resort before falling through to create: an admin may have staged a
        // tenant migration for this user (Entra → Entra, moving tenants), in which
        // case we rebind their existing identity to (tid, oid). Failing that, an
        // admin may instead have staged a *provider* migration onto Entra (e.g.
        // Wayd-local → Entra), which TryApplyPendingProviderMigration handles —
        // without this call a migration staged onto Entra was write-only state that
        // no sign-in path ever consulted.
        return await TryApplyPendingTenantMigration(tenantId, objectId, upn)
            ?? await TryApplyPendingProviderMigration(LoginProviders.MicrosoftEntraId, tenantId, objectId, upn);
    }

    /// <summary>
    /// If a user has <c>PendingMigrationTenantId == tenantId</c> and a UPN matching the
    /// signed-in token, atomically:
    ///   1. Deactivate their active <see cref="UserIdentity"/> row (UnlinkReason = TenantMigration).
    ///   2. Insert a new active row with (provider, tenantId, objectId).
    ///   3. Clear PendingMigrationTenantId.
    /// Returns the user on success; null if no migration was staged or no match found.
    /// The user's <c>Id</c> is preserved, so all downstream FKs remain valid.
    /// Also completes an admin-created Entra user's first link: <see cref="CreateAsync"/>
    /// stages one, and such a user has no active row to deactivate.
    /// </summary>
    /// <remarks>
    /// Internal (rather than private) so unit tests can exercise the rebind decision
    /// directly, without driving the surrounding <see cref="GetOrCreateFromPrincipalAsync"/>
    /// which depends on the Graph client.
    /// </remarks>
    internal async Task<ApplicationUser?> TryApplyPendingTenantMigration(string tenantId, string objectId, string? upn)
    {
        if (string.IsNullOrWhiteSpace(upn))
        {
            _logger.LogInformation(
                "Pending tenant migration rebind skipped for tenant {TenantId} (subject {ObjectId}): no UPN/email resolved from token.",
                tenantId, objectId);
            return null;
        }

        // Match on UPN (case-insensitive) to scope the lookup. A bare email match
        // would risk rebinding the wrong user if two ApplicationUser rows share an
        // email — match by both UserName (UPN-shaped) and NormalizedEmail to cover
        // tokens whose UPN is the email and accounts whose Email isn't UPN-shaped.
        var normalized = upn.ToUpperInvariant();
        var openSince = _dateTimeProvider.Now - StagedLinks.Lifetime;
        var candidate = await _userManager.Users
            .FirstOrDefaultAsync(u =>
                u.PendingMigrationTenantId == tenantId &&
                u.PendingMigrationStagedAt >= openSince &&
                u.LoginProvider == LoginProviders.MicrosoftEntraId &&
                (u.NormalizedUserName == normalized || u.NormalizedEmail == normalized));

        if (candidate is null)
        {
            // The most common silent fall-through: a UPN resolved, but no user has a
            // migration staged for THIS token's tenant whose UserName/Email matches.
            // Surface whether anyone is staged for this tenant at all (without their
            // identity) vs. staged-but-UPN-mismatch, so we can tell a wrong-target-tenant
            // from a UPN/email-shape mismatch. Falls through to the create path next.
            // The extra CountAsync only runs when Warning logging is enabled, and the
            // UPN is the datum being diagnosed — this matches the existing Warning-level
            // logs in the create path that carry the identifier for operator correlation.
            if (_logger.IsEnabled(LogLevel.Warning))
            {
                var stagedForTenantCount = await _userManager.Users
                    .CountAsync(u => u.PendingMigrationTenantId == tenantId
                        && u.LoginProvider == LoginProviders.MicrosoftEntraId);
                _logger.LogWarning(
                    "Pending tenant migration rebind found no match for tenant {TenantId} (subject {ObjectId}) by UPN/email {Upn}. " +
                    "Users staged for this tenant (any UPN): {StagedForTenantCount}. Falling through to create path.",
                    tenantId, objectId, upn, stagedForTenantCount);
            }
            return null;
        }

        // Run the deactivate + insert + flag-clear together. Failure of any step
        // rolls back the others — without the transaction we could deactivate the
        // old identity then fail to insert the new one (locking the user out), or
        // commit identity changes but leave PendingMigrationTenantId set (which would
        // cause the rebind path to re-trigger on the next login and produce a
        // duplicate-active-row error).
        await _userIdentityStore.ExecuteInTransaction(async ct =>
        {
            await _userIdentityStore.DeactivateAllActive(candidate.Id, _dateTimeProvider.Now, UserIdentityUnlinkReasons.TenantMigration, ct);

            await _userIdentityStore.Add(new UserIdentity
            {
                Id = Guid.NewGuid(),
                UserId = candidate.Id,
                Provider = LoginProviders.MicrosoftEntraId,
                ProviderTenantId = tenantId,
                ProviderSubject = objectId,
                IsActive = true,
                LinkedAt = _dateTimeProvider.Now,
            }, ct);

            candidate.CompleteTenantMigration(tenantId, EventActor.System, _dateTimeProvider.Now);
            var updateResult = await _userManager.UpdateAsync(candidate);
            if (!updateResult.Succeeded)
            {
                candidate.ClearDomainEvents();

                // Throw so ExecuteInTransaction rolls back — the deactivate + insert
                // above must not commit if we couldn't clear the flag.
                _logger.LogError("Failed to clear the pending migration flag for user {UserId}: {Errors}",
                    candidate.Id, string.Join(", ", updateResult.Errors.Select(e => e.Description)));
                throw new InternalServerException("Sign-in could not complete the tenant migration. Contact an administrator.");
            }

            // Every session open now came through the old tenant: the one this sign-in opens is issued after the rebind commits.
            await _refreshTokenStore.RevokeAll(candidate.Id, UserRefreshTokenRevokeReasons.SignInChanged, ct);
        });

        _logger.LogInformation(
            "Tenant migration completed for user {UserId}: rebound to tenant {TenantId} (subject {ObjectId}).",
            candidate.Id, tenantId, objectId);

        return candidate;
    }

    /// <summary>
    /// Resolves a user from a validated GenericOidc token. Handles the pending
    /// provider migration case and finds existing identities by (provider, sub).
    /// Does not create new users — GenericOidc user provisioning is a follow-up.
    /// </summary>
    public async Task<(string Id, string? EmployeeId)?> ResolveFromGenericOidcPrincipalAsync(
        string providerName,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        // Standard OIDC subject claim
        var subject = principal.FindFirstValue("sub");
        if (string.IsNullOrWhiteSpace(subject))
        {
            _logger.LogError("GenericOidc token from provider {Provider} is missing the 'sub' claim.", providerName);
            throw new InternalServerException("Token missing subject claim.");
        }

        // Email for migration matching; standard OIDC email claim
        var email = principal.FindFirstValue(ClaimTypes.Email)
            ?? principal.FindFirstValue("email");

        // Only an address the provider says it verified may match a staged migration.
        if (email is not null && !IsEmailVerified(principal))
        {
            _logger.LogWarning(
                "Provider migration skipped for provider {Provider}: the token does not carry email_verified=true.",
                providerName);
            email = null; // treat as no email — rebind won't fire
        }

        // GenericOidc providers are single-tenant per row — no tid claim; tenant
        // is implicit from the provider configuration itself. Store null to keep
        // the schema consistent with how single-tenant rows are represented.
        var identity = await _userIdentityStore.FindActive(providerName, tenantId: null, subject);
        if (identity is not null)
        {
            return (identity.User!.Id, identity.User.EmployeeId?.ToString());
        }

        // No active identity for this provider + subject. Check for a staged
        // provider migration — an admin may have marked this user to switch to
        // this provider, in which case we rebind on this first login.
        var migrated = await TryApplyPendingProviderMigration(providerName, providerTenantId: null, subject, email);
        if (migrated is not null)
        {
            return (migrated.Id, migrated.EmployeeId?.ToString());
        }

        // User not found — new-user provisioning for GenericOidc is not yet
        // implemented. Return null so the caller can reject with an appropriate
        // message rather than creating a partial user record.
        return null;
    }

    /// <summary>
    /// If a user has <c>PendingMigrationProviderId == providerName</c> and an email
    /// matching the signed-in token, atomically:
    ///   1. Deactivate their active <see cref="UserIdentity"/> row (UnlinkReason = ProviderRelinked).
    ///   2. Insert a new active row with (providerName, providerTenantId, subject).
    ///   3. Update <c>LoginProvider</c> to the new provider and clear <c>PendingMigrationProviderId</c>.
    /// Returns the user on success; null if no migration was staged or no match found.
    /// The user's <c>Id</c> is preserved, so all downstream FKs remain valid.
    /// </summary>
    /// <remarks>
    /// Internal (rather than private) so unit tests can exercise the rebind decision
    /// directly.
    /// </remarks>
    internal async Task<ApplicationUser?> TryApplyPendingProviderMigration(
        string providerName,
        string? providerTenantId,
        string subject,
        string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return null;
        }

        // Match on email (case-insensitive) to scope the lookup. The admin staged
        // the migration on a specific user; email is the cross-provider identifier
        // we can reliably compare at login time. No LoginProvider filter: a local
        // (Wayd) account is exactly the primary staged-migration scenario —
        // StageProviderMigration accepts local users and the docs advertise
        // Wayd→OIDC, so excluding them here left every such migration permanently
        // stuck (see EnsureEntraIdentityRowAsync, which — deliberately — refuses to
        // link a local account, so this rebind is the only path that can do it).
        var normalized = email.ToUpperInvariant();
        var openSince = _dateTimeProvider.Now - StagedLinks.Lifetime;
        var candidate = await _userManager.Users
            .FirstOrDefaultAsync(u =>
                u.PendingMigrationProviderId == providerName &&
                u.PendingProviderMigrationStagedAt >= openSince &&
                (u.NormalizedUserName == normalized || u.NormalizedEmail == normalized));

        if (candidate is null)
        {
            return null;
        }

        var now = _dateTimeProvider.Now;

        await _userIdentityStore.ExecuteInTransaction(async ct =>
        {
            await _userIdentityStore.DeactivateAllActive(candidate.Id, now, UserIdentityUnlinkReasons.ProviderRelinked, ct);

            await _userIdentityStore.Add(new UserIdentity
            {
                Id = Guid.NewGuid(),
                UserId = candidate.Id,
                Provider = providerName,
                ProviderTenantId = providerTenantId,
                ProviderSubject = subject,
                IsActive = true,
                LinkedAt = now,
            }, ct);

            candidate.CompleteProviderMigration(providerName, EventActor.System, now);
            var updateResult = await _userManager.UpdateAsync(candidate);
            if (!updateResult.Succeeded)
            {
                candidate.ClearDomainEvents();
                _logger.LogError("Failed to apply the pending provider migration for user {UserId}: {Errors}",
                    candidate.Id, string.Join(", ", updateResult.Errors.Select(e => e.Description)));
                throw new InternalServerException("Sign-in could not complete the provider migration. Contact an administrator.");
            }

            // Every session open now came through the old provider: the one this sign-in opens is issued after the rebind commits.
            await _refreshTokenStore.RevokeAll(candidate.Id, UserRefreshTokenRevokeReasons.SignInChanged, ct);
        });

        var localPasswordCleared = await ClearLocalPasswordAfterRelink(candidate);

        _logger.LogInformation(
            "Provider migration completed for user {UserId}: rebound to provider {Provider} (subject {Subject}). " +
            "LocalPasswordCleared={LocalPasswordCleared}.",
            candidate.Id, providerName, subject, localPasswordCleared);

        return candidate;
    }

    /// <summary>
    /// Clears the password hash of a user who has just been rebound <i>onto</i> an
    /// external provider. The hash is unreachable at login (TokenService gates on an
    /// active Wayd identity, which the rebind deactivated), but removing it makes the
    /// intent explicit and prevents a future bug if that gate ever moves.
    /// </summary>
    /// <remarks>
    /// Direction-sensitive, and callable only in the local→external direction. Call it
    /// <b>after</b> <c>LoginProvider</c> has been set to the destination provider — it
    /// reads that field to confirm the direction, and a user landing on
    /// <see cref="LoginProviders.Wayd"/> needs their password kept (or newly set, as in
    /// <c>ConvertToLocalAccount</c>), never removed.
    ///
    /// Every path that relinks a user onto an external provider must set
    /// <c>LoginProvider</c> and call this. Skipping either leaves the account in a split
    /// state — <c>LoginProvider = Wayd</c> alongside a live external identity row —
    /// which has had to be repaired by hand before.
    /// </remarks>
    /// <returns>
    /// <c>true</c> when no local credential remains. <c>false</c> means the removal
    /// failed and was logged; the caller has already committed its rebind and must not
    /// treat this as a reason to fail, only as a reason not to claim a clean migration.
    /// </returns>
    private async Task<bool> ClearLocalPasswordAfterRelink(ApplicationUser user)
    {
        if (user.LoginProvider == LoginProviders.Wayd)
        {
            throw new InvalidOperationException(
                $"ClearLocalPasswordAfterRelink called for user {user.Id} whose LoginProvider is still " +
                "Wayd. It clears the credential for the local→external direction only, and must run " +
                "after LoginProvider has been set to the destination provider.");
        }

        if (user.PasswordHash is null)
        {
            return true;
        }

        var result = await _userManager.RemovePasswordAsync(user);
        if (!result.Succeeded)
        {
            // Deliberately not thrown. This runs after the rebind transaction has
            // committed, so there is nothing left to roll back and no retry path —
            // the next sign-in resolves on the triple and never re-enters the
            // migration. Throwing would report a migration that did succeed as failed.
            // The leftover hash is unreachable at login (EnsureActiveIdentityAsync
            // requires an active Wayd identity, which the rebind deactivated), so this
            // is a cleanup gap for an admin to close, not an open credential.
            _logger.LogError(
                "Provider migration for user {UserId} completed, but clearing their local password failed: {Errors}. " +
                "The hash is unreachable at login but should be cleared manually.",
                user.Id, string.Join(", ", result.Errors.Select(e => e.Description)));
            return false;
        }

        return true;
    }

    private async Task<ApplicationUser> CreateOrUpdateFromPrincipalAsync(ClaimsPrincipal principal, RegistrationPolicy policy)
    {
        string principalObjectId = principal.GetObjectId() ?? throw new InternalServerException("Principal ObjectId is missing or null.");

        // Same identifier the migration rebind keys on — tokens (especially from a
        // migrated-into tenant) may omit `upn` or surface it under a non-schema claim
        // name, so resolve through the shared fallback chain.
        string? email = ResolveEntraUpn(principal);
        string? username = principal.GetDisplayName();

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(username))
        {
            // Diagnostic: we couldn't resolve the email/UPN or display name from the
            // token. Log which claim TYPES are present (not their values — avoid
            // leaking PII) so we can see the actual token shape: a missing `upn`/
            // `preferred_username`/`email` points to a token-config/shape problem,
            // not a code mapping bug.
            var presentClaimTypes = string.Join(", ", principal.Claims.Select(c => c.Type).Distinct());
            _logger.LogError(
                "Username {Username} or Email {Email} not valid. EmailResolved={EmailResolved}, UsernameResolved={UsernameResolved}. Claim types present on token: [{ClaimTypes}].",
                username,
                email,
                !string.IsNullOrWhiteSpace(email),
                !string.IsNullOrWhiteSpace(username),
                presentClaimTypes);
            throw new InternalServerException("Username or Email not valid.");
        }

        // Reaching here means ResolveUserByEntraIdentityAsync returned null: no active
        // (tenant, subject) identity, no NULL-tenant upgrade, and the pending-migration
        // rebind did not fire — either none was staged, or one was staged but didn't
        // match this token's tenant/UPN. We're now on the link-existing-or-create path.
        // Log it so a sign-in that *should* have rebound (but fell through to create) is
        // distinguishable from a genuine first-time/new user.
        // Trace control flow with a stable, non-PII identifier rather than the
        // username/email, which can land in broad log sinks.
        _logger.LogInformation("Entra create/link path entered for ObjectId {ObjectId}.", principalObjectId);

        // Reject an explicitly unverified email before it is used to match any
        // existing account, mirroring the GenericOidc provider-migration path. A
        // token-supplied address the directory has not confirmed is not evidence of
        // who the presenter is. GetOrCreateFromPrincipalAsync has already suppressed
        // the same token's UPN, so neither staged-migration rebind saw it either.
        var emailIsUnverified = IsEmailExplicitlyUnverified(principal);

        // A match here is on display name or UPN/email — both mutable Entra directory
        // attributes, neither of which proves ownership of the Wayd account. It scopes
        // the *denial*, never a link: adopting an existing account requires an
        // admin-staged migration, which ResolveUserByEntraIdentityAsync already tried.
        var existing = emailIsUnverified
            ? null
            : await _userManager.FindByNameAsync(username) ?? await _userManager.FindByEmailAsync(email);

        if (existing is not null)
        {
            // Nothing has been mutated at this point, and nothing must be: the user
            // keeps their active UserIdentity (and, for a local account, their password),
            // so they can carry on signing in with their current provider until an admin
            // stages the migration. Falling through to create would instead give someone
            // who already has an account a second, duplicate one.
            _logger.LogWarning(
                "Entra sign-in denied for ObjectId {ObjectId} on tenant {TenantId}: an existing account matched by " +
                "display name or UPN/email, but no admin-staged migration authorizes linking it. " +
                "MatchedUserProvider={MatchedUserProvider}.",
                principalObjectId, principal.GetTenantId(), existing.LoginProvider);

            throw new ForbiddenException(
                "An account already exists for this identity but is not linked to this identity provider. " +
                "Contact an administrator to have it migrated.");
        }

        if (emailIsUnverified)
        {
            _logger.LogWarning(
                "Entra sign-in denied for ObjectId {ObjectId}: email_verified=false on token.",
                principalObjectId);

            throw new ForbiddenException(
                "This identity provider has not verified your email address. Contact an administrator.");
        }

        string principalTenantId = principal.GetTenantId() ?? throw new InternalServerException("Principal TenantId is missing or null.");

        // Once any user exists this is not the first, and the registration gates apply here, before the employee
        // lookup and name resolution, with no lock to take. With none, whether it is the first is decided under the
        // first-run setup lock below.
        var anyUserExists = await _userManager.Users.AnyAsync();
        if (anyUserExists)
            EnsureAutoRegistration(policy, username, email);

        // Linked on the tenant-vouched sign-in name only, never the `email` claim the account's address may have come
        // from: a user or guest inviter can set that to anyone's address and so claim their employee record.
        var employeeMatchIdentifier = ResolveEntraMigrationIdentifier(principal);
        Guid? employeeId = null;
        if (employeeMatchIdentifier is not null)
        {
            employeeId = await GetEmployeeIdByEmail(employeeMatchIdentifier);
        }
        else
        {
            _logger.LogWarning(
                "Entra token for ObjectId {ObjectId} carries no upn or preferred_username claim; the new user is not matched to an employee.",
                principalObjectId);
        }

        if (anyUserExists)
            EnsureEmployeeRecord(policy, employeeId, username, email);

        var (firstName, lastName, nameSource) = await ResolveEntraUserName(principal, employeeId);
        if (firstName is null || lastName is null)
        {
            _logger.LogWarning(
                "Entra sign-in denied for ObjectId {ObjectId}: no first and last name in the token's given/family name claims, a matched employee record, or the token's name claim.",
                principalObjectId);
            throw new ForbiddenException(
                "Your identity provider did not supply your first and last name, so your account cannot be created. Contact an administrator.");
        }

        if (nameSource != EntraNameSource.Claims && _logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation(
                "Entra token for ObjectId {ObjectId} carries no given/family name claims; the new user's name comes from {NameSource}.",
                principalObjectId, nameSource);
        }

        var user = new ApplicationUser
        {
            FirstName = firstName,
            LastName = lastName,
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            UserName = username,
            NormalizedUserName = username.ToUpperInvariant(),
            EmailConfirmed = true,
            PhoneNumberConfirmed = true,
            IsActive = true,
            EmployeeId = employeeId,
            LoginProvider = LoginProviders.MicrosoftEntraId,
        };
        user.RecordCreation(EventActor.System, _dateTimeProvider.Now);
        var roleIdsByName = await GetRoleIdsByName(CancellationToken.None);

        // The account, its role and its identity row land together. Apart, a first user created without Admin would
        // leave the install with a user and no administrator, and every later sign-in would no longer be the first.
        IdentityResult result = IdentityResult.Success;
        string? roleName = null;
        var isFirstUser = false;
        try
        {
            await _userIdentityStore.ExecuteInTransaction(async ct =>
            {
                // Without the lock, first-run setup or another first sign-in, on any instance, could also find no
                // user and make a second administrator. Users are never removed back to none, so once one exists
                // the answer cannot change and the lock is not needed.
                if (!anyUserExists)
                {
                    await _userIdentityStore.AcquireFirstRunSetupLock(ct);
                    isFirstUser = !await _userManager.Users.AnyAsync(ct);

                    // Another caller made the first user while this one waited: it is an ordinary registration.
                    if (!isFirstUser)
                    {
                        EnsureAutoRegistration(policy, username, email);
                        EnsureEmployeeRecord(policy, employeeId, username, email);
                    }
                }

                // Resolved before anything is written, so a default role that cannot be granted leaves no account
                // behind.
                roleName = isFirstUser ? ApplicationRoles.Admin : await ResolveDefaultRoleName(policy);

                result = await _userManager.CreateAsync(user);
                if (!result.Succeeded)
                {
                    user.ClearDomainEvents();
                    throw new UserCreationRollbackException();
                }

                result = await AddToRoleRecorded(user, roleName, roleIdsByName, EventActor.System);
                if (!result.Succeeded)
                    throw new UserCreationRollbackException();

                await EnsureEntraIdentityRowAsync(user, principalTenantId, principalObjectId);
            });
        }
        catch (UserCreationRollbackException)
        {
            _logger.LogError("Error creating user from principal with role {RoleName}: {Errors}",
                roleName, result.Errors.Select(e => e.Description));
            throw new InternalServerException("Validation Errors Occurred.");
        }

        if (isFirstUser)
            _logger.LogInformation("User {UserId} created as the first administrator by signing in through Microsoft Entra ID.", user.Id);

        return user;
    }

    private async Task EnsureEntraIdentityRowAsync(ApplicationUser user, string tenantId, string objectId)
    {
        // Idempotent for the new-user case, and enforces the "exactly one active
        // identity per user" invariant. Any prior active row is marked inactive with
        // reason ProviderRelinked.
        var exists = await _userIdentityStore.ExistsActive(user.Id, LoginProviders.MicrosoftEntraId);
        if (exists)
        {
            return;
        }

        // Second layer behind the deny in CreateOrUpdateFromPrincipalAsync, and the
        // last one before the destructive step: DeactivateAllActive below would revoke
        // a local user's Wayd identity and hand their account to whoever presented this
        // token. A local account moves to SSO only through an admin-staged migration
        // (TryApplyPendingProviderMigration), never through a sign-in.
        if (user.LoginProvider == LoginProviders.Wayd)
        {
            _logger.LogError(
                "Refused to bind an Entra identity to local user {UserId}: local accounts migrate to SSO only via an admin-staged migration.",
                user.Id);
            throw new ForbiddenException(
                "This account is a local Wayd account and cannot be linked to single sign-on. Contact an administrator.");
        }

        await _userIdentityStore.DeactivateAllActive(user.Id, _dateTimeProvider.Now, UserIdentityUnlinkReasons.ProviderRelinked);

        await _userIdentityStore.Add(new UserIdentity
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            Provider = LoginProviders.MicrosoftEntraId,
            ProviderTenantId = tenantId,
            ProviderSubject = objectId,
            IsActive = true,
            LinkedAt = _dateTimeProvider.Now,
        });
    }

    public async Task<Result<string>> CreateAsync(CreateUserCommand command, CancellationToken cancellationToken)
    {
        await EnsureMayGrant(command.RoleNames, cancellationToken);

        // An admin-created Entra user has no oid until they sign in, and a sign-in can
        // no longer link to an existing account by email alone (that was an account
        // takeover). Creating the user is the admin's authorization, so record it as a
        // staged link to one tenant; TryApplyPendingTenantMigration completes it on
        // the first sign-in from that tenant whose UPN/email matches.
        string? firstSignInTenantId = null;
        if (command.LoginProvider == LoginProviders.MicrosoftEntraId)
        {
            var tenant = await ResolveFirstSignInTenant(command.TenantId, cancellationToken);
            if (tenant.IsFailure)
                return Result.Failure<string>(tenant.Error);

            firstSignInTenantId = tenant.Value;
        }

        // Use email as the username for admin-created users
        var user = new ApplicationUser
        {
            FirstName = command.FirstName,
            LastName = command.LastName,
            Email = command.Email,
            NormalizedEmail = command.Email.ToUpperInvariant(),
            UserName = command.Email,
            NormalizedUserName = command.Email.ToUpperInvariant(),
            EmailConfirmed = true,
            PhoneNumberConfirmed = true,
            IsActive = true,
            LockoutEnabled = true,
            EmployeeId = command.EmployeeId,
            PhoneNumber = command.PhoneNumber,
            LoginProvider = command.LoginProvider,
            MustChangePassword = command.LoginProvider == LoginProviders.Wayd && command.MustChangePassword,
        };

        var actor = CurrentActor();
        var now = _dateTimeProvider.Now;
        if (user.MustChangePassword)
            user.TemporaryPasswordSetAt = now;

        user.RecordCreation(actor, now);
        if (firstSignInTenantId is not null)
        {
            user.StageTenantMigration(firstSignInTenantId, actor, now);
        }

        var roleIdsByName = await GetRoleIdsByName(cancellationToken);

        // User creation, role assignment, and the Wayd identity row must land
        // together. Partial failure — user exists with no active Wayd identity —
        // would leave a local user who cannot log in (TokenService gates on the
        // identity row). Run the whole thing in a transaction so any failure rolls
        // back the user.
        IdentityResult? result = null;
        try
        {
            await _userIdentityStore.ExecuteInTransaction(async ct =>
            {
                result = command.LoginProvider == LoginProviders.Wayd
                    ? await _userManager.CreateAsync(user, command.Password!)
                    : await _userManager.CreateAsync(user);

                if (!result.Succeeded)
                {
                    user.ClearDomainEvents();

                    // Throw to force rollback. Outer catch swallows this sentinel;
                    // `result` carries the validation errors back to the caller.
                    throw new UserCreationRollbackException();
                }

                user.RecordRolesChange([], RoleIds(command.RoleNames, roleIdsByName), actor, now);

                result = await _userManager.AddToRolesAsync(user, command.RoleNames);
                if (!result.Succeeded)
                {
                    user.ClearDomainEvents();

                    // Same rollback contract as the create failure above: throw the
                    // sentinel so the transaction unwinds and the user isn't left
                    // persisted without roles. `result` carries the errors back.
                    throw new UserCreationRollbackException();
                }

                // Wayd (local) users get an identity row immediately, keyed by the
                // stable ApplicationUser.Id (usernames are mutable). Entra users
                // created by an admin have no oid yet — their row is written by the
                // staged first-sign-in link set above.
                if (command.LoginProvider == LoginProviders.Wayd)
                {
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
                }
            }, cancellationToken);
        }
        catch (UserCreationRollbackException)
        {
            // Expected when UserManager.CreateAsync returned a failing IdentityResult
            // inside the transaction. Fall through — the block below formats the
            // error response from `result`.
        }

        if (result is null || !result.Succeeded)
        {
            var errors = result is null
                ? "User creation failed."
                : string.Join(", ", result.Errors.Select(e => e.Description));
            _logger.LogError("Error creating user: {Errors}", errors);
            return Result.Failure<string>(errors);
        }

        _logger.LogInformation("User {UserId} created successfully.", user.Id);
        return Result.Success(user.Id);
    }

    public async Task<IReadOnlyList<string>> GetEntraTenantIds(CancellationToken cancellationToken)
    {
        var provider = await _oidcProviderRegistry.GetByName(LoginProviders.MicrosoftEntraId, cancellationToken);
        return provider?.AllowedTenantIds ?? [];
    }

    /// <summary>
    /// The tenant an admin-created Entra user's first sign-in is linked from: the
    /// requested one, which must be on the provider's allowlist, or the provider's
    /// only allowed tenant when none is given.
    /// </summary>
    private async Task<Result<string>> ResolveFirstSignInTenant(string? requestedTenantId, CancellationToken cancellationToken)
    {
        var provider = await _oidcProviderRegistry.GetByName(LoginProviders.MicrosoftEntraId, cancellationToken);
        var allowed = provider?.AllowedTenantIds ?? [];
        if (allowed.Count == 0)
            return Result.Failure<string>("Microsoft Entra ID is not configured. Add it under Settings → Identity Providers first.");

        if (!string.IsNullOrWhiteSpace(requestedTenantId))
        {
            var match = allowed.FirstOrDefault(t => t.Equals(requestedTenantId.Trim(), StringComparison.OrdinalIgnoreCase));
            return match is null
                ? Result.Failure<string>("The tenant is not allowed by the Microsoft Entra ID provider.")
                : Result.Success(match);
        }

        return allowed.Count == 1
            ? Result.Success(allowed[0])
            : Result.Failure<string>("Choose the tenant this user will sign in from.");
    }

    private sealed class UserCreationRollbackException : Exception { }

    public async Task<Result<string>> CreateFirstAdministrator(CreateUserCommand command, CancellationToken cancellationToken)
    {
        var outcome = Result.Failure<string>("Setup has already been completed.");
        try
        {
            await _userIdentityStore.ExecuteInTransaction(async ct =>
            {
                // Without the lock, two instances could each find no user and each create an administrator.
                await _userIdentityStore.AcquireFirstRunSetupLock(ct);

                // Nobody is signed in yet, so nobody could be allowed to grant Admin; an empty user table is the
                // authority, as it is when the first sign-in through an identity provider is made the administrator.
                if (await _userManager.Users.AnyAsync(ct))
                    return;

                outcome = await CreateAsync(command with { RoleNames = [] }, ct);
                if (outcome.IsFailure)
                    throw new UserCreationRollbackException();

                var user = await _userManager.FindByIdAsync(outcome.Value)
                    ?? throw new InternalServerException("The first administrator was not found after being created.");

                // Committed without Admin, the account would make every retry refused as setup already done.
                var granted = await AddToRoleRecorded(user, ApplicationRoles.Admin, await GetRoleIdsByName(ct), EventActor.System);
                if (!granted.Succeeded)
                    throw new InternalServerException("The first administrator could not be made an Admin.");
            }, cancellationToken);
        }
        catch (UserCreationRollbackException)
        {
            // The outcome holds why the account was refused; the throw only unwound the transaction.
        }

        if (outcome.IsSuccess)
            _logger.LogInformation("User {UserId} created as the first administrator.", outcome.Value);

        return outcome;
    }

    public async Task UpdateAsync(UpdateUserCommand command, string userId)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user is null)
        {
            _logger.LogError("User with id {UserId} not found.", userId);
            throw new NotFoundException("User Not Found.");
        }

        var actor = CurrentActor();
        var now = _dateTimeProvider.Now;

        // An address that differs only in case is kept as stored.
        var emailChanged = !string.Equals(user.Email, command.Email, StringComparison.OrdinalIgnoreCase);
        var employeeLinkChanged = command.ManageEmployeeLink && user.EmployeeId != command.EmployeeId;

        // Linking yourself to an employee takes on that employee's leadership and place in the manager chain.
        // The loaded id, not the requested one: the lookup ignores case, so the request's could name the caller in
        // another case and still pass for someone else.
        if (employeeLinkChanged)
            EnsureNotSelf(user.Id, OwnEmployeeLink);

        // The email is the address people sync links an unlinked user to an employee by, so changing your own is
        // linking yourself by another route.
        if (emailChanged)
            EnsureNotSelf(user.Id, OwnEmail);

        // A user editing their own account through Settings → Access → Users needs only the endpoint's permission.
        if (user.Id != _currentUser.GetUserId())
            await EnsureMayManage(user, CancellationToken.None);

        user.UpdateDetails(command.FirstName, command.LastName, emailChanged ? command.Email : user.Email, command.PhoneNumber, actor, now);

        if (emailChanged)
        {
            user.NormalizedEmail = command.Email.ToUpperInvariant();
            user.UserName = command.Email;
            user.NormalizedUserName = command.Email.ToUpperInvariant();
        }

        // The employee link is resolved by email elsewhere (GetEmployeeIdByEmail on registration,
        // UpdateMissingEmployeeIds); a command changes it only when it says it manages the link,
        // since a null EmployeeId alone cannot tell "leave it" from "clear it".
        if (employeeLinkChanged)
        {
            user.ChangeEmployeeLink(command.EmployeeId, actor, now);
        }

        var result = await _userManager.UpdateAsync(user);
        if (!result.Succeeded)
        {
            user.ClearDomainEvents();
            _logger.LogError("Error updating user: {Errors}", result.Errors.Select(e => e.Description));
            throw new InternalServerException("Update profile failed");
        }

        await _signInManager.RefreshSignInAsync(user);
    }

    public async Task UpdateProfile(UpdateProfileCommand command, string userId)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user is null)
        {
            _logger.LogError("User with id {UserId} not found.", userId);
            throw new NotFoundException("User Not Found.");
        }

        user.UpdateDetails(command.FirstName, command.LastName, user.Email, command.PhoneNumber, CurrentActor(), _dateTimeProvider.Now);

        var result = await _userManager.UpdateAsync(user);
        if (!result.Succeeded)
        {
            user.ClearDomainEvents();
            _logger.LogError("Error updating profile: {Errors}", result.Errors.Select(e => e.Description));
            throw new InternalServerException("Update profile failed");
        }

        await _signInManager.RefreshSignInAsync(user);
    }

    public async Task<Result> ChangePasswordAsync(string userId, ChangePasswordCommand command, CancellationToken cancellationToken)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user is null)
        {
            _logger.LogError("User with id {UserId} not found.", userId);
            throw new NotFoundException("User Not Found.");
        }

        if (user.LoginProvider != LoginProviders.Wayd)
        {
            return Result.Failure("Password change is only available for local accounts.");
        }

        // A wrong current password counts toward lockout as a failed sign-in does, or a stolen session could guess
        // at it freely; a locked-out user may not try. An administrator protected from lockout is throttled instead.
        var now = _dateTimeProvider.Now.ToDateTimeOffset();
        var throttled = await LastAdministrator.IsProtected(_userManager, _roleManager, user, now);
        if (throttled ? !await LastAdministrator.TryTakeAttempt(_userManager, user, now) : await _userManager.IsLockedOutAsync(user))
        {
            return Result.Failure(TooManyWrongPasswords);
        }

        user.RecordPasswordChange(CurrentActor(), _dateTimeProvider.Now);

        // Cleared before the change so its own save writes them with the new hash.
        var mustChangePassword = user.MustChangePassword;
        var temporaryPasswordSetAt = user.TemporaryPasswordSetAt;
        user.MustChangePassword = false;
        user.TemporaryPasswordSetAt = null;

        IdentityResult result = IdentityResult.Success;
        await _userIdentityStore.ExecuteInTransaction(async ct =>
        {
            result = await _userManager.ChangePasswordAsync(user, command.CurrentPassword, command.NewPassword);
            if (result.Succeeded)
                await _refreshTokenStore.RevokeAll(user.Id, UserRefreshTokenRevokeReasons.PasswordChanged, ct);
        }, cancellationToken);
        if (!result.Succeeded)
        {
            user.MustChangePassword = mustChangePassword;
            user.TemporaryPasswordSetAt = temporaryPasswordSetAt;
            user.ClearDomainEvents();
            var errors = string.Join(", ", result.Errors.Select(e => e.Description));
            _logger.LogWarning("Password change failed for user {UserId}: {Errors}", userId, errors);
            if (result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.PasswordMismatch)))
                await CountFailedPassword(user, throttled, now);
            return Result.Failure(errors);
        }

        if (throttled)
            await LastAdministrator.RecordSuccess(_userManager, user);

        _logger.LogInformation("Password changed successfully for user {UserId}.", userId);
        return Result.Success();
    }

    /// <summary>The refusal of a change-password attempt made while the user is locked out or throttled.</summary>
    private const string TooManyWrongPasswords = "Too many wrong passwords. Try again later.";

    /// <summary>
    /// Counts a wrong current password toward <paramref name="user"/>'s lockout, recording the lockout when it starts
    /// one. An administrator protected from lockout (<paramref name="throttled"/>) is throttled instead, as at sign-in.
    /// </summary>
    private async Task CountFailedPassword(ApplicationUser user, bool throttled, DateTimeOffset now)
    {
        if (throttled)
        {
            await LastAdministrator.RecordFailure(_userManager, user, now);
            return;
        }

        await _userManager.AccessFailedAsync(user);
        if (await _userManager.IsLockedOutAsync(user))
        {
            user.RecordLockout(CurrentActor(), _dateTimeProvider.Now);
            var recorded = await _userManager.UpdateAsync(user);
            if (!recorded.Succeeded)
                user.ClearDomainEvents();
        }
    }

    public async Task<Result> ResetPasswordAsync(ResetPasswordCommand command, CancellationToken cancellationToken)
    {
        var user = await _userManager.FindByIdAsync(command.UserId);
        if (user is null)
        {
            _logger.LogError("User with id {UserId} not found.", command.UserId);
            throw new NotFoundException("User Not Found.");
        }

        if (user.LoginProvider != LoginProviders.Wayd)
        {
            return Result.Failure("Password reset is only available for local accounts.");
        }

        await EnsureMayManage(user, cancellationToken);

        var wasLockedOut = await _userManager.IsLockedOutAsync(user);
        var token = await _userManager.GeneratePasswordResetTokenAsync(user);

        // Applied before the reset so its save writes them with the new hash and the event.
        user.ResetPassword(endLockout: wasLockedOut, CurrentActor(), _dateTimeProvider.Now);

        IdentityResult result = IdentityResult.Success;
        await _userIdentityStore.ExecuteInTransaction(async ct =>
        {
            result = await _userManager.ResetPasswordAsync(user, token, command.NewPassword);
            if (result.Succeeded)
                await _refreshTokenStore.RevokeAll(user.Id, UserRefreshTokenRevokeReasons.PasswordReset, ct);
        }, cancellationToken);
        if (!result.Succeeded)
        {
            user.ClearDomainEvents();
            var errors = string.Join(", ", result.Errors.Select(e => e.Description));
            _logger.LogWarning("Password reset failed for user {UserId}: {Errors}", command.UserId, errors);
            return Result.Failure(errors);
        }

        if (wasLockedOut)
        {
            _logger.LogInformation("Lockout cleared for user {UserId} during password reset.", command.UserId);
        }

        _logger.LogInformation("Password reset successfully for user {UserId}.", command.UserId);
        return Result.Success();
    }

    public async Task<Result> UnlockUserAsync(string userId)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user is null)
        {
            _logger.LogError("User with id {UserId} not found.", userId);
            throw new NotFoundException("User Not Found.");
        }

        if (!await _userManager.IsLockedOutAsync(user))
        {
            return Result.Failure("User is not currently locked out.");
        }

        await EnsureMayManage(user, CancellationToken.None);

        user.Unlock(CurrentActor(), _dateTimeProvider.Now);
        var result = await _userManager.UpdateAsync(user);
        if (!result.Succeeded)
            return Failed(user, result, "unlock the user");

        _logger.LogInformation("User {UserId} unlocked by admin.", userId);
        return Result.Success();
    }

    public async Task<Result> UpdateMissingEmployeeIds(CancellationToken cancellationToken)
    {
        var users = await _userManager.Users.Where(u => !u.EmployeeId.HasValue && !string.IsNullOrEmpty(u.Email)).ToListAsync(cancellationToken);
        if (users.Count == 0)
            return Result.Success();

        // Email is the cross-source-stable User↔Employee link key. The active PeopleSync
        // connector owns Employee.Email. Linking on the user's address is safe only because the user
        // never sets it: it comes from the identity provider at registration, an administrator, or
        // SyncUsersFromEmployeeRecords — the profile has no email (UpdateProfileCommand), and must
        // never gain one, or anyone could claim an unlinked employee by typing their address.
        // Case-insensitive match. Project e.Email, not e.Email.Value —
        // Email is mapped with a value converter, so .Value is untranslatable and throws at runtime.
        var employees = await _db.Employees
            .Select(e => new { e.Id, e.Email })
            .ToListAsync(cancellationToken);
        var employeeIdByEmail = employees
            .GroupBy(e => e.Email.Value, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Last().Id, StringComparer.OrdinalIgnoreCase);

        // Employees already spoken for. One user per employee is a database invariant
        // (UX_Users_EmployeeId), and Employee.Email is connector-owned and mutable — so a renamed
        // employee can resolve by email to a second, still-unlinked user. Claiming an employee twice
        // used to pass silently; it is now a DbUpdateException that would abort the whole backfill.
        var linkedEmployeeIds = await _userManager.Users
            .Where(u => u.EmployeeId.HasValue)
            .Select(u => u.EmployeeId!.Value)
            .ToHashSetAsync(cancellationToken);

        var actor = SyncActor();

        foreach (var user in users)
        {
            if (string.IsNullOrEmpty(user.Email)) continue;
            if (!employeeIdByEmail.TryGetValue(user.Email, out var employeeId)) continue;

            if (!linkedEmployeeIds.Add(employeeId))
            {
                // Also covers two users in this same batch resolving to one employee.
                _logger.LogWarning(
                    "Skipped linking user {UserId} to employee {EmployeeId}: that employee is already linked to another user.",
                    user.Id, employeeId);
                continue;
            }

            user.ChangeEmployeeLink(employeeId, actor, _dateTimeProvider.Now);
            var result = await _userManager.UpdateAsync(user);
            if (!result.Succeeded)
            {
                DiscardRejectedUpdate(user);
                _logger.LogError("Error updating employeeId on user {UserId}: {Errors}", user.Id, result.Errors.Select(e => e.Description));
            }
        }

        return Result.Success();
    }

    public async Task<Result> SyncUsersFromEmployeeRecords(CancellationToken cancellationToken)
    {
        // A user follows the employee they are linked to, read after the sync's upsert, so the employee id is the
        // key and the payload is not consulted: an incremental sync's payload holds only changed employees, and an
        // address match would let a user follow an employee someone else is linked to. An unlinked user is left
        // alone; UpdateMissingEmployeeIds, which runs first, links the ones an address can.
        var users = await _userManager.Users
            .Where(u => u.EmployeeId.HasValue)
            .ToListAsync(cancellationToken);

        _logger.LogDebug("{UserCount} linked users found.", users.Count);
        if (users.Count == 0)
            return Result.Success();

        // Project e.Email, not e.Email.Value: Email is mapped with a value converter, so .Value is untranslatable.
        var linkedEmployeeIds = users.Select(u => u.EmployeeId!.Value).ToList();
        var employees = await _db.Employees
            .Where(e => linkedEmployeeIds.Contains(e.Id))
            .Select(e => new { e.Id, e.Name.FirstName, e.Name.LastName, e.Email, e.IsActive })
            .ToDictionaryAsync(e => e.Id, cancellationToken);

        var actor = SyncActor();

        foreach (var user in users)
        {
            if (!employees.TryGetValue(user.EmployeeId!.Value, out var employee))
                continue;

            var now = _dateTimeProvider.Now;
            var deactivating = user.IsActive && !employee.IsActive;
            if (deactivating)
            {
                var administrators = await LoadAdministrators(cancellationToken);
                if (administrators.LosesTheLast(administrators.WithoutUser(user.Id)))
                {
                    _logger.LogWarning("User {UserId} was left active although their employee record is inactive: no other active user holds every permission.", user.Id);
                    deactivating = false;
                }
            }

            var before = (user.FirstName, user.LastName, user.Email, user.UserName, user.IsActive);
            var emailChanged = !string.Equals(user.Email, employee.Email, StringComparison.OrdinalIgnoreCase);

            user.UpdateDetails(employee.FirstName, employee.LastName, employee.Email, user.PhoneNumber, actor, now);
            // The username is the email: left behind, local sign-in would still want the old address, and the old
            // address would stay reserved against the account its owner signs in with next.
            if (emailChanged)
            {
                user.UserName = user.Email;
                user.NormalizedUserName = user.Email!.ToUpperInvariant();
            }
            if (employee.IsActive)
                user.Activate(actor, now);
            else if (deactivating)
                user.Deactivate(actor, now);

            // Every run visits every linked user, and the store writes a new concurrency stamp on every update.
            if (before == (user.FirstName, user.LastName, user.Email, user.UserName, user.IsActive))
                continue;

            IdentityResult result = IdentityResult.Success;
            if (deactivating)
            {
                await _userIdentityStore.ExecuteInTransaction(async ct =>
                {
                    result = await _userManager.UpdateAsync(user);
                    if (result.Succeeded)
                        await _refreshTokenStore.RevokeAll(user.Id, UserRefreshTokenRevokeReasons.Deactivated, ct);
                }, cancellationToken);
            }
            else
            {
                result = await _userManager.UpdateAsync(user);
            }
            if (result.Succeeded)
            {
                _logger.LogInformation("User {UserId} updated.", user.Id);
            }
            else
            {
                DiscardRejectedUpdate(user);
                _logger.LogError("Error updating user {UserId}: {Errors}", user.Id, result.Errors.Select(e => e.Description));
            }
        }

        return Result.Success();
    }

    /// <summary>
    /// Drops a user whose update the manager rejected from a loop that goes on to update others. The rejected
    /// values stay on the tracked entity, and the next user's save writes every tracked change: without the
    /// validation the manager just refused, and, after a concurrency failure, failing that user's save too.
    /// </summary>
    private void DiscardRejectedUpdate(ApplicationUser user)
    {
        user.ClearDomainEvents();
        _db.Entry(user).State = EntityState.Detached;
    }

    /// <summary>
    /// The people sync, attributed to whoever started it; a scheduled run runs as the system and is started by nobody.
    /// </summary>
    private EventActor SyncActor()
    {
        var userId = _currentUser.GetUserId();
        return EventActor.Sync(string.IsNullOrEmpty(userId) || userId == SystemIdentity.UserId ? null : userId);
    }

    private async Task<Guid?> GetEmployeeIdByEmail(string email)
    {
        // User-to-Employee linkage is keyed on email regardless of which PeopleSync connector
        // is currently active. EmployeeNumber's value depends on the source's preferences
        // (Entra User.Id, Workday Employee_ID, etc.) and isn't a stable cross-source key.
        var employeeId = await _dispatcher.Send(new GetEmployeeByEmailQuery(email));
        if (employeeId is null)
        {
            _logger.LogWarning("Employee with email {Email} not found.", email);
        }

        // One user per employee is a database invariant (UX_Users_EmployeeId). Employee.Email is
        // connector-owned and mutable, so an employee renamed onto a new address can resolve here for
        // a second user — which would fail the insert and block that user's sign-in outright. Treat an
        // already-claimed employee as "no match": the user is still created, just unlinked, and an
        // admin can sort out the correct link from Settings → Users.
        if (employeeId.HasValue && await _userManager.Users.AnyAsync(u => u.EmployeeId == employeeId.Value))
        {
            _logger.LogWarning(
                "Employee {EmployeeId} (email {Email}) is already linked to another user; leaving the new user unlinked.",
                employeeId.Value, email);
            return null;
        }

        return employeeId;
    }

    /// <summary>Where a new Entra user's first and last name were found.</summary>
    private enum EntraNameSource
    {
        /// <summary>The token's given/family name claims.</summary>
        Claims,

        /// <summary>The employee record the user is being linked to.</summary>
        Employee,

        /// <summary>The token's <c>name</c> claim, split by <see cref="SplitDisplayName"/>.</summary>
        DisplayName,
    }

    /// <summary>
    /// Resolves a new Entra user's first and last name: the token's <c>given_name</c>/<c>family_name</c>, then the
    /// linked employee's name, then the <c>name</c> claim split by <see cref="SplitDisplayName"/>. Each source is taken only when
    /// it yields both names, so a token carrying just one of the claims falls through as a whole.
    /// <para>
    /// The token is the access token issued for the API, which carries the name claims only when the app
    /// registration adds them as optional claims, so the later sources are the usual path, not an edge case. The
    /// validator keeps short JWT claim names; the mapped <see cref="ClaimTypes"/> names are read only as a fallback.
    /// </para>
    /// </summary>
    /// <returns>Both names and their source, or nulls when no source yields both.</returns>
    private async Task<(string? FirstName, string? LastName, EntraNameSource Source)> ResolveEntraUserName(
        ClaimsPrincipal principal, Guid? employeeId)
    {
        var givenName = (principal.FindFirstValue("given_name") ?? principal.FindFirstValue(ClaimTypes.GivenName))?.Trim();
        var familyName = (principal.FindFirstValue("family_name") ?? principal.FindFirstValue(ClaimTypes.Surname))?.Trim();
        if (!string.IsNullOrEmpty(givenName) && !string.IsNullOrEmpty(familyName))
            return (givenName, familyName, EntraNameSource.Claims);

        if (employeeId.HasValue)
        {
            var employee = await _dispatcher.Send(new GetEmployeeQuery(employeeId.Value));
            if (!string.IsNullOrWhiteSpace(employee?.FirstName) && !string.IsNullOrWhiteSpace(employee.LastName))
                return (employee.FirstName.Trim(), employee.LastName.Trim(), EntraNameSource.Employee);
        }

        var split = SplitDisplayName(principal.FindFirstValue("name"));
        return split is { } names
            ? (names.FirstName, names.LastName, EntraNameSource.DisplayName)
            : (null, null, EntraNameSource.Claims);
    }

    /// <summary>
    /// Splits a display name into first and last name: "Last, First" (the form many directories use) at its single
    /// comma, otherwise "First Last" at its first space.
    /// </summary>
    /// <returns>Both names, or null when the name does not yield both.</returns>
    private static (string FirstName, string LastName)? SplitDisplayName(string? displayName)
    {
        if (string.IsNullOrWhiteSpace(displayName))
            return null;

        const StringSplitOptions options = StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries;

        var commaParts = displayName.Split(',', options);
        if (displayName.Count(c => c == ',') == 1)
            return commaParts is { Length: 2 } ? (commaParts[1], commaParts[0]) : null;

        var spaceParts = displayName.Trim().Split(' ', 2, options);
        return spaceParts is { Length: 2 } ? (spaceParts[0], spaceParts[1]) : null;
    }
}
