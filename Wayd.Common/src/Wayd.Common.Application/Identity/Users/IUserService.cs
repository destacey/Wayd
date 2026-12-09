using System.Security.Claims;

namespace Wayd.Common.Application.Identity.Users;

public interface IUserService : ITransientService
{
    Task<bool> ExistsWithNameAsync(string name);

    Task<bool> ExistsWithEmailAsync(string email, string? exceptId = null);

    Task<bool> ExistsWithPhoneNumberAsync(string phoneNumber, string? exceptId = null);

    /// <summary>
    /// Whether another user is already linked to the given employee. Backs the server-side
    /// one-user-per-employee rule, which the database enforces with a filtered unique index on
    /// <c>Identity.Users.EmployeeId</c>; validating here turns that constraint violation into a
    /// readable message instead of a 500.
    /// </summary>
    Task<bool> ExistsWithEmployeeIdAsync(Guid employeeId, string? exceptId = null);

    /// <summary>
    /// The employee linked to the given user, or <c>null</c> when the user has no link (or does not
    /// exist). A narrow projection rather than <see cref="GetAsync"/> because this runs on the
    /// per-request path behind <see cref="Interfaces.ICurrentPrincipal.GetEmployeeId"/>.
    /// </summary>
    Task<Guid?> GetEmployeeIdAsync(string userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// The ids of the users linked to any of the given employees. An employee with no linked user contributes
    /// nothing, so the result can be shorter than the input. Lets a change recorded against employees reach the
    /// accounts that act for them.
    /// </summary>
    Task<IReadOnlyList<string>> GetUserIdsForEmployees(IReadOnlyCollection<Guid> employeeIds, CancellationToken cancellationToken);

    Task<List<UserDetailsDto>> GetListAsync(CancellationToken cancellationToken);

    Task<UserDetailsDto?> GetAsync(string userId, CancellationToken cancellationToken);

    Task<List<UserDetailsDto>> GetUsersWithRole(string roleId, CancellationToken cancellationToken);

    Task<int> GetUsersWithRoleCount(string roleId, CancellationToken cancellationToken);

    Task<int> GetCountAsync(CancellationToken cancellationToken);

    Task<string?> GetEmailAsync(string userId);

    Task<List<UserRoleDto>> GetRolesAsync(string userId, bool includeUnassigned, CancellationToken cancellationToken);

    Task<Result> AssignRolesAsync(AssignUserRolesCommand command, CancellationToken cancellationToken);

    Task<Result> ManageRoleUsersAsync(ManageRoleUsersCommand command, CancellationToken cancellationToken);

    Task<List<string>> GetPermissionsAsync(string userId, CancellationToken cancellationToken);

    Task<bool> HasPermissionAsync(string userId, string permission, CancellationToken cancellationToken = default);

    Task<Result> ActivateUserAsync(ActivateUserCommand command, CancellationToken cancellationToken);

    Task<Result> DeactivateUserAsync(DeactivateUserCommand command, CancellationToken cancellationToken);

    Task<(string Id, string? EmployeeId)> GetOrCreateFromPrincipalAsync(ClaimsPrincipal principal);

    /// <summary>
    /// Resolves a user from a validated GenericOidc token principal: an existing identity, then a staged provider
    /// migration, then a new account when the provider's registration policy allows one. Returns null when the user is
    /// unknown and the provider does not register new users; throws <c>ForbiddenException</c> when the policy or the
    /// token refuses a registration.
    /// </summary>
    Task<(string Id, string? EmployeeId)?> GetOrCreateFromGenericOidcPrincipalAsync(
        string providerName,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken);

    Task UpdateAsync(UpdateUserCommand command, string userId);

    /// <summary>
    /// Updates the caller's own name and phone number. The email is not part of a profile and stays as it is.
    /// </summary>
    Task UpdateProfile(UpdateProfileCommand command, string userId);

    /// <summary>
    /// Creates the first user and makes them an Admin, for first-run setup. Refused once any user exists. The
    /// grant is recorded as the system's, since nobody is signed in to make it.
    /// </summary>
    /// <remarks>
    /// Holds the first-run setup lock for its transaction, so concurrent calls from any instance create at most one
    /// administrator. Called inside an open unit of work it joins it, and a failure leaves that unit of work to roll
    /// back; otherwise it commits on its own.
    /// </remarks>
    Task<Result<string>> CreateFirstAdministrator(CreateUserCommand command, CancellationToken cancellationToken);

    Task<Result<string>> CreateAsync(CreateUserCommand command, CancellationToken cancellationToken);

    /// <summary>
    /// The tenants a Microsoft Entra ID user can sign in from — the Entra provider's
    /// allowlist, empty when no Entra provider is configured.
    /// </summary>
    Task<IReadOnlyList<string>> GetEntraTenantIds(CancellationToken cancellationToken);

    Task<Result> ChangePasswordAsync(string userId, ChangePasswordCommand command, CancellationToken cancellationToken);

    Task<Result> ResetPasswordAsync(ResetPasswordCommand command, CancellationToken cancellationToken);

    Task<Result> UnlockUserAsync(string userId);

    Task<Result> UpdateMissingEmployeeIds(CancellationToken cancellationToken);

    /// <summary>
    /// Brings every user linked to an employee in line with that employee record: name, email, and active state.
    /// Runs after the people sync has upserted the employees; an unlinked user is not touched.
    /// </summary>
    Task<Result> SyncUsersFromEmployeeRecords(CancellationToken cancellationToken);

    Task<UserPreferencesDto> GetPreferences(string userId, CancellationToken cancellationToken);

    Task<Result> UpdatePreferences(string userId, UserPreferencesDto preferences, CancellationToken cancellationToken);

    Task<UserThemeConfigDto?> GetThemeConfig(string userId, CancellationToken cancellationToken);

    Task<Result> UpdateThemeConfig(string userId, UserThemeConfigDto? themeConfig, CancellationToken cancellationToken);

    /// <summary>The user's saved home page arrangement, with no widgets when they use the default.</summary>
    Task<UserHomeLayoutDto> GetHomeLayout(string userId, CancellationToken cancellationToken);

    /// <summary>
    /// Replaces the user's home page arrangement, leaving their other preferences as they are. An empty list
    /// clears it, so the default applies again.
    /// </summary>
    Task<Result> UpdateHomeLayout(string userId, UserHomeLayoutDto layout, CancellationToken cancellationToken);

    /// <summary>
    /// Stages an Entra tenant migration for multiple users in one transaction. Users
    /// are re-validated server-side (still Entra, still on the source tenant, no
    /// pending migration) so a stale client list can't stage the wrong users; the
    /// result reports which were staged and which were skipped.
    /// </summary>
    Task<Result<BulkTenantMigrationResult>> StageBulkTenantMigration(StageBulkTenantMigrationCommand command, CancellationToken cancellationToken);

    /// <summary>
    /// Lists users bound to the given provider via an active identity on the given
    /// source tenant, excluding any with a migration already pending — the selectable
    /// candidates for a bulk migration off that tenant.
    /// </summary>
    Task<Result<IReadOnlyList<TenantMigrationCandidateDto>>> GetTenantMigrationCandidates(Guid providerId, string sourceTenantId, CancellationToken cancellationToken);

    /// <summary>
    /// Lists users on the given provider with a staged-but-incomplete tenant migration.
    /// </summary>
    Task<Result<IReadOnlyList<PendingTenantMigrationDto>>> GetPendingTenantMigrations(Guid providerId, CancellationToken cancellationToken);

    /// <summary>
    /// Cancels one user's pending tenant migration. Staging is bulk only
    /// (<see cref="StageBulkTenantMigration"/>); cancelling has no bulk equivalent.
    /// </summary>
    Task<Result> CancelTenantMigration(string userId, CancellationToken cancellationToken);

    Task<Result> StageProviderMigration(StageProviderMigrationCommand command, CancellationToken cancellationToken);

    /// <summary>
    /// Stages the tenant an Entra user with no active identity links from on their next
    /// sign-in, replacing any tenant already staged. Refused for a user who can already sign
    /// in: moving them is a tenant migration.
    /// </summary>
    Task<Result> StageEntraSignInTenant(StageEntraSignInTenantCommand command, CancellationToken cancellationToken);

    Task<Result> CancelProviderMigration(string userId, CancellationToken cancellationToken);

    Task<Result> ConvertToLocalAccount(ConvertToLocalAccountCommand command, CancellationToken cancellationToken);

    Task<List<UserIdentityDto>> GetIdentityHistory(string userId, CancellationToken cancellationToken);
}