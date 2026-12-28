using CSharpFunctionalExtensions;
using FluentValidation.Results;
using Mapster;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Wayd.Common.Application.Identity.OidcProviders;
using Wayd.Common.Domain.Events.Identity;

namespace Wayd.Infrastructure.Identity;

internal class RoleService(
    RoleManager<ApplicationRole> roleManager,
    UserManager<ApplicationUser> userManager,
    WaydDbContext db,
    IOidcProviderDefaultRoleChecker defaultRoleChecker,
    ICurrentUser currentUser,
    IDateTimeProvider dateTimeProvider,
    ILogger<RoleService> logger) : IRoleService
{
    private readonly RoleManager<ApplicationRole> _roleManager = roleManager;
    private readonly UserManager<ApplicationUser> _userManager = userManager;
    private readonly WaydDbContext _db = db;
    private readonly IOidcProviderDefaultRoleChecker _defaultRoleChecker = defaultRoleChecker;
    private readonly ICurrentUser _currentUser = currentUser;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;
    private readonly ILogger<RoleService> _logger = logger;

    /// <summary>Every permission a role may hold.</summary>
    private static readonly HashSet<string> _catalog = [.. ApplicationPermissions.All.Select(p => p.Name)];

    public async Task<List<RoleListDto>> GetList(CancellationToken cancellationToken)
        => await _roleManager.Roles.ProjectToType<RoleListDto>().ToListAsync(cancellationToken);

    public async Task<int> GetCount(CancellationToken cancellationToken) =>
        await _roleManager.Roles.CountAsync(cancellationToken);

    public async Task<bool> Exists(string roleName, string? excludeId) =>
        await _roleManager.FindByNameAsync(roleName)
            is ApplicationRole existingRole
            && existingRole.Id != excludeId;

    public async Task<RoleDto?> GetById(string id, CancellationToken cancellationToken)
    {
        var role = await _db.Roles.SingleOrDefaultAsync(x => x.Id == id, cancellationToken);

        return role?.Adapt<RoleDto>();
    }

    public async Task<RoleDto?> GetByIdWithPermissions(string roleId, CancellationToken cancellationToken)
    {
        var role = await GetById(roleId, cancellationToken);
        if (role == null)
        {
            _logger.LogDebug("Role {RoleId} not found when loading permissions.", roleId);
            return null;
        }

        role.Permissions = await _db.RoleClaims
            .Where(c => c.RoleId == roleId && c.ClaimType == ApplicationClaims.Permission)
            .Select(c => c.ClaimValue!)
            .ToListAsync(cancellationToken);

        return role;
    }

    public async Task<string> CreateOrUpdate(CreateOrUpdateRoleCommand request)
    {
        if (string.IsNullOrEmpty(request.Id))
        {
            _logger.LogInformation("Role create requested for {RoleName} by user {UserId}.", request.Name, _currentUser.GetUserId());

            var role = new ApplicationRole(request.Name, request.Description);
            role.RecordCreation(CurrentActor(), _dateTimeProvider.Now);
            var result = await _roleManager.CreateAsync(role);

            if (!result.Succeeded)
            {
                role.ClearDomainEvents();
                _logger.LogWarning("Role create failed for {RoleName}: {Errors}",
                    request.Name, string.Join("; ", result.Errors.Select(e => e.Description)));
                HandleValidationErrors(result);

                throw new InternalServerException("Register role failed");
            }

            _logger.LogInformation("Role {RoleName} ({RoleId}) created by user {UserId}.", role.Name, role.Id, _currentUser.GetUserId());

            return role.Id;
        }
        else
        {
            _logger.LogInformation("Role update requested for {RoleId} by user {UserId}.", request.Id, _currentUser.GetUserId());

            var role = await _roleManager.FindByIdAsync(request.Id);

            if (role is null)
            {
                _logger.LogWarning("Role update failed: role {RoleId} not found.", request.Id);
                throw new NotFoundException("Role Not Found");
            }

            if (ApplicationRoles.IsDefault(role.Name!))
            {
                _logger.LogWarning("Role update denied: {RoleName} ({RoleId}) is a built-in system role.", role.Name, role.Id);
                throw new ConflictException(string.Format("Not allowed to modify {0} Role.", role.Name));
            }

            role.Update(request.Name, request.Description, CurrentActor(), _dateTimeProvider.Now);
            var result = await _roleManager.UpdateAsync(role);

            if (!result.Succeeded)
            {
                role.ClearDomainEvents();
                _logger.LogWarning("Role update failed for {RoleId}: {Errors}",
                    role.Id, string.Join("; ", result.Errors.Select(e => e.Description)));
                HandleValidationErrors(result);

                throw new InternalServerException("Update role failed");
            }

            _logger.LogInformation("Role {RoleName} ({RoleId}) updated by user {UserId}.", role.Name, role.Id, _currentUser.GetUserId());

            return role.Id;
        }
    }

    public async Task<Result> UpdatePermissions(UpdateRolePermissionsCommand request, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Role permissions update requested for {RoleId} by user {UserId}.", request.RoleId, _currentUser.GetUserId());

        var role = await _roleManager.FindByIdAsync(request.RoleId);
        if (role is null)
        {
            _logger.LogWarning("Role permissions update failed: role {RoleId} not found.", request.RoleId);
            throw new NotFoundException("Role Not Found");
        }

        if (role.Name == ApplicationRoles.Admin)
        {
            _logger.LogWarning("Role permissions update denied: {RoleName} ({RoleId}) permissions are not modifiable.", role.Name, role.Id);
            return Result.Failure("Not allowed to modify Permissions for this Role.");
        }

        var requested = request.Permissions
            .Where(p => !string.IsNullOrEmpty(p) && !ApplicationPermissions.Retired.Contains(p))
            .ToHashSet();

        // A claim the catalog does not define is checked by no endpoint, so it can only be a mistake, or a permission
        // a later release defines and that would then be granted without anyone having chosen it.
        var unknown = requested.Where(p => !_catalog.Contains(p)).Order(StringComparer.Ordinal).ToList();
        if (unknown.Count > 0)
        {
            _logger.LogWarning("Role permissions update rejected for {RoleId}: unknown permissions {Permissions}.", role.Id, unknown);
            return Result.Failure($"Unknown permissions: {string.Join(", ", unknown)}.");
        }

        // Auto-registration grants a provider's default role to everyone who signs in, so it must not come to grant a
        // privileged or withheld permission after the provider was set up with it.
        if (!DefaultRoleRules.MayBeDefault(role.Name!, requested)
            && await _defaultRoleChecker.CountProvidersUsingRole(role.Id, cancellationToken) > 0)
        {
            _logger.LogWarning("Role permissions update rejected for {RoleId}: it is an identity provider's default role.", role.Id);
            return Result.Failure("This role is an identity provider's default role, so it cannot grant a privileged permission or one the Admin role does not include. Choose another default role first.");
        }

        var administrators = await Administrators.Load(_userManager, _roleManager, cancellationToken);
        if (administrators.LosesTheLast(administrators.WithRolePermissions(role.Name!, requested)))
        {
            _logger.LogWarning("Role permissions update rejected for {RoleId}: no active user would hold every permission the Admin role has.", role.Id);
            return Result.Failure(Administrators.KeepOne);
        }

        var currentClaims = await _db.RoleClaims
            .Where(c => c.RoleId == role.Id)
            .ToListAsync(cancellationToken);
        var currentValues = currentClaims.Select(c => c.ClaimValue!).ToHashSet();

        var toRemove = currentClaims.Where(c => !requested.Contains(c.ClaimValue!)).ToList();
        var toAdd = requested.Where(p => !currentValues.Contains(p)).ToList();

        _db.RoleClaims.RemoveRange(toRemove);
        _db.RoleClaims.AddRange(toAdd.Select(permission => new ApplicationRoleClaim
        {
            RoleId = role.Id,
            ClaimType = ApplicationClaims.Permission,
            ClaimValue = permission,
            CreatedBy = _currentUser.GetUserId()
        }));

        role.RecordPermissionsChange(
            currentClaims.Where(c => c.ClaimType == ApplicationClaims.Permission).Select(c => c.ClaimValue!),
            requested,
            CurrentActor(),
            _dateTimeProvider.Now);

        await using (var unitOfWork = await _db.BeginUnitOfWork(cancellationToken))
        {
            var removesElevation = toRemove.Any(c => ApplicationPermissions.ElevationAreaOf(c.ClaimValue!) is not null);
            if (removesElevation)
                await _db.AcquireElevationLock(cancellationToken);

            await _db.SaveChangesAsync(cancellationToken);

            if (removesElevation)
            {
                var memberIds = await _db.UserRoles.Where(ur => ur.RoleId == role.Id).Select(ur => ur.UserId).ToListAsync(cancellationToken);
                await _db.EndUngrantedElevations(memberIds, CurrentActor(), _dateTimeProvider.Now, cancellationToken);
            }

            await unitOfWork.CommitAsync(cancellationToken);
        }

        _logger.LogInformation("Role {RoleName} ({RoleId}) permissions updated by user {UserId}: {Added} added, {Removed} removed.",
            role.Name, role.Id, _currentUser.GetUserId(), toAdd.Count, toRemove.Count);

        return Result.Success();
    }

    public async Task<string> Delete(string id)
    {
        _logger.LogInformation("Role delete requested for {RoleId} by user {UserId}.", id, _currentUser.GetUserId());

        var role = await _roleManager.FindByIdAsync(id);

        if (role is null)
        {
            _logger.LogWarning("Role delete failed: role {RoleId} not found.", id);
            throw new NotFoundException("Role Not Found");
        }

        if (ApplicationRoles.IsDefault(role.Name!))
        {
            _logger.LogWarning("Role delete denied: {RoleName} ({RoleId}) is a built-in system role.", role.Name, role.Id);
            throw new ConflictException(string.Format("Not allowed to delete the {0} Role.", role.Name));
        }

        var usersInRole = (await _userManager.GetUsersInRoleAsync(role.Name!)).Count;
        if (usersInRole > 0)
        {
            _logger.LogWarning("Role delete denied: {RoleName} ({RoleId}) is assigned to {UserCount} user(s).",
                role.Name, role.Id, usersInRole);
            throw new ConflictException(string.Format("Not allowed to delete the {0} Role as it is currently assigned to users.", role.Name));
        }

        // A provider pinning this role as its auto-registration default blocks the delete. The FK (ON DELETE NO
        // ACTION) is the backstop; this check turns its violation into a clear error before the database is touched.
        var dependentProviders = await _defaultRoleChecker.CountProvidersUsingRole(role.Id, CancellationToken.None);
        if (dependentProviders > 0)
        {
            _logger.LogWarning("Role delete denied: {RoleName} ({RoleId}) is the default registration role for {ProviderCount} identity provider(s).",
                role.Name, role.Id, dependentProviders);
            throw new ConflictException(string.Format(
                "Not allowed to delete the {0} Role as it is the default registration role for {1} identity provider(s).",
                role.Name, dependentProviders));
        }

        role.RecordDeletion(CurrentActor(), _dateTimeProvider.Now);
        var result = await _roleManager.DeleteAsync(role);

        if (!result.Succeeded)
        {
            role.ClearDomainEvents();
            _logger.LogWarning("Role delete failed for {RoleId}: {Errors}",
                role.Id, string.Join("; ", result.Errors.Select(e => e.Description)));

            throw new InternalServerException("Delete role failed");
        }

        _logger.LogInformation("Role {RoleName} ({RoleId}) deleted by user {UserId}.", role.Name, role.Id, _currentUser.GetUserId());

        return string.Format("Role {0} Deleted.", role.Name);
    }

    private EventActor CurrentActor() =>
        _currentUser.GetUserId() is { Length: > 0 } userId ? EventActor.User(userId) : EventActor.Anonymous;

    /// <summary>Turns a duplicate role name in <paramref name="result"/> into a validation failure on <c>Name</c>.</summary>
    /// <exception cref="Wayd.Common.Application.Exceptions.ValidationException">The role name is already taken.</exception>
    private void HandleValidationErrors(IdentityResult result)
    {
        if (result.Errors.Any(e => e.Code == "DuplicateRoleName"))
        {
            var duplicateRoleName = result.Errors.First(e => e.Code == "DuplicateRoleName");
            var failures = new List<ValidationFailure>()
            {
                new ValidationFailure("Name", duplicateRoleName.Description)
            };

            throw new ValidationException(failures);
        }
    }
}