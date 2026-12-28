using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Wayd.Common.Application.Exceptions;
using Wayd.Common.Application.Identity.Roles;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.Persistence;
using Wayd.Common.Domain.Authorization;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Events.Identity;
using Wayd.Common.Domain.Identity;
using Wayd.Common.Domain.Interfaces;
using Wayd.Infrastructure.Identity;
using Wayd.Tests.Shared;
using NotFoundException = Wayd.Common.Application.Exceptions.NotFoundException;

namespace Wayd.Infrastructure.Tests.Sut.Identity;

public class RoleServiceTests
{
    private readonly Mock<RoleManager<ApplicationRole>> _mockRoleManager;
    private readonly Mock<UserManager<ApplicationUser>> _mockUserManager;
    private readonly Mock<IOidcProviderDefaultRoleChecker> _mockDefaultRoleChecker;
    private readonly Mock<ICurrentUser> _mockCurrentUser;
    private readonly Mock<ILogger<RoleService>> _mockLogger;
    private readonly TestingDateTimeProvider _dateTimeProvider;

    public RoleServiceTests()
    {
        var roleStore = new Mock<IRoleStore<ApplicationRole>>();
        _mockRoleManager = new Mock<RoleManager<ApplicationRole>>(
            roleStore.Object, null!, null!, null!, null!);

        var userStore = new Mock<IUserStore<ApplicationUser>>();
        _mockUserManager = new Mock<UserManager<ApplicationUser>>(
            userStore.Object, null!, null!, null!, null!, null!, null!, null!, null!);

        _mockDefaultRoleChecker = new Mock<IOidcProviderDefaultRoleChecker>();
        _mockCurrentUser = new Mock<ICurrentUser>();
        _mockLogger = new Mock<ILogger<RoleService>>();
        _dateTimeProvider = new TestingDateTimeProvider(DateTime.UtcNow);
    }

    private RoleService CreateSut()
    {
        return new RoleService(
            _mockRoleManager.Object,
            _mockUserManager.Object,
            null!, // WaydDbContext - not used by Create/Delete methods
            _mockDefaultRoleChecker.Object,
            _mockCurrentUser.Object,
            _dateTimeProvider,
            _mockLogger.Object);
    }

    private static IReadOnlyCollection<DomainEvent> RaisedEvents(IEntity entity) => entity.DomainEvents;

    #region CreateOrUpdate - Create

    [Fact]
    public async Task CreateOrUpdate_ShouldCreateRole_WhenIdIsEmpty()
    {
        // Arrange
        var command = new CreateOrUpdateRoleCommand(null, "NewRole", "A new role");
        ApplicationRole? created = null;
        _mockRoleManager
            .Setup(x => x.CreateAsync(It.IsAny<ApplicationRole>()))
            .Callback<ApplicationRole>(r => created = r)
            .ReturnsAsync(IdentityResult.Success);

        var sut = CreateSut();

        // Act
        var result = await sut.CreateOrUpdate(command);

        // Assert
        result.Should().NotBeNullOrWhiteSpace();
        _mockRoleManager.Verify(x => x.CreateAsync(It.Is<ApplicationRole>(r =>
            r.Name == "NewRole" && r.Description == "A new role")), Times.Once);
        RaisedEvents(created!).Should().ContainSingle().Which.Should().BeOfType<ApplicationRoleCreatedEvent>()
            .Which.RoleName.Should().Be("NewRole");
    }

    [Fact]
    public async Task CreateOrUpdate_ShouldThrow_WhenCreateFails()
    {
        // Arrange
        var command = new CreateOrUpdateRoleCommand(null, "NewRole", null);
        ApplicationRole? created = null;
        _mockRoleManager
            .Setup(x => x.CreateAsync(It.IsAny<ApplicationRole>()))
            .Callback<ApplicationRole>(r => created = r)
            .ReturnsAsync(IdentityResult.Failed(new IdentityError { Description = "Failed" }));

        var sut = CreateSut();

        // Act
        var act = () => sut.CreateOrUpdate(command);

        // Assert
        await act.Should().ThrowAsync<InternalServerException>();
        RaisedEvents(created!).Should().BeEmpty("nothing was saved, so nothing may be recorded");
    }

    [Fact]
    public async Task CreateOrUpdate_ShouldThrowValidation_WhenDuplicateRoleName()
    {
        // Arrange
        var command = new CreateOrUpdateRoleCommand(null, "Admin", null);
        _mockRoleManager
            .Setup(x => x.CreateAsync(It.IsAny<ApplicationRole>()))
            .ReturnsAsync(IdentityResult.Failed(new IdentityError
            {
                Code = "DuplicateRoleName",
                Description = "Role name 'Admin' is already taken."
            }));

        var sut = CreateSut();

        // Act
        var act = () => sut.CreateOrUpdate(command);

        // Assert
        await act.Should().ThrowAsync<ValidationException>();
    }

    #endregion

    #region CreateOrUpdate - Update

    [Fact]
    public async Task CreateOrUpdate_ShouldUpdateRole_WhenIdIsProvided()
    {
        // Arrange
        var existingRole = new ApplicationRole("OldName", "Old description");
        var command = new CreateOrUpdateRoleCommand("role-1", "UpdatedName", "Updated description");

        _mockRoleManager.Setup(x => x.FindByIdAsync("role-1")).ReturnsAsync(existingRole);
        _mockRoleManager.Setup(x => x.UpdateAsync(existingRole)).ReturnsAsync(IdentityResult.Success);

        var sut = CreateSut();

        // Act
        var result = await sut.CreateOrUpdate(command);

        // Assert
        result.Should().NotBeNullOrWhiteSpace();
        existingRole.Name.Should().Be("UpdatedName");
        existingRole.Description.Should().Be("Updated description");
        _mockRoleManager.Verify(x => x.UpdateAsync(existingRole), Times.Once);
        var updated = RaisedEvents(existingRole).Should().ContainSingle().Which.Should().BeOfType<ApplicationRoleDetailsUpdatedEvent>().Subject;
        updated.Name.Should().Be("UpdatedName");
        updated.Description.Should().Be("Updated description");
        updated.Previous.Should().Be(new ApplicationRoleDetails("OldName", "Old description"));
    }

    [Fact]
    public async Task CreateOrUpdate_ShouldThrowAndRecordNothing_WhenUpdateFails()
    {
        // Arrange
        var existingRole = new ApplicationRole("OldName", "Old description");
        var command = new CreateOrUpdateRoleCommand("role-1", "UpdatedName", null);

        _mockRoleManager.Setup(x => x.FindByIdAsync("role-1")).ReturnsAsync(existingRole);
        _mockRoleManager.Setup(x => x.UpdateAsync(existingRole))
            .ReturnsAsync(IdentityResult.Failed(new IdentityError { Description = "Failed" }));

        var sut = CreateSut();

        // Act
        var act = () => sut.CreateOrUpdate(command);

        // Assert
        await act.Should().ThrowAsync<InternalServerException>();
        RaisedEvents(existingRole).Should().BeEmpty("nothing was saved, so nothing may be recorded");
    }

    [Fact]
    public async Task CreateOrUpdate_ShouldThrowNotFound_WhenRoleDoesNotExist()
    {
        // Arrange
        _mockRoleManager.Setup(x => x.FindByIdAsync("missing")).ReturnsAsync((ApplicationRole?)null);
        var command = new CreateOrUpdateRoleCommand("missing", "Name", null);

        var sut = CreateSut();

        // Act
        var act = () => sut.CreateOrUpdate(command);

        // Assert
        await act.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task CreateOrUpdate_ShouldThrowConflict_WhenUpdatingDefaultRole()
    {
        // Arrange
        var adminRole = new ApplicationRole(ApplicationRoles.Admin);
        _mockRoleManager.Setup(x => x.FindByIdAsync("admin-id")).ReturnsAsync(adminRole);

        var command = new CreateOrUpdateRoleCommand("admin-id", "RenamedAdmin", null);
        var sut = CreateSut();

        // Act
        var act = () => sut.CreateOrUpdate(command);

        // Assert
        await act.Should().ThrowAsync<ConflictException>()
            .WithMessage("*Not allowed to modify*Admin*");
    }

    #endregion

    #region Delete

    [Fact]
    public async Task Delete_ShouldDeleteRole_WhenRoleExistsAndIsNotDefault()
    {
        // Arrange
        var role = new ApplicationRole("CustomRole", "A custom role") { Id = "role-1" };
        _mockRoleManager.Setup(x => x.FindByIdAsync("role-1")).ReturnsAsync(role);
        _mockUserManager.Setup(x => x.GetUsersInRoleAsync("CustomRole")).ReturnsAsync([]);
        _mockRoleManager.Setup(x => x.DeleteAsync(role)).ReturnsAsync(IdentityResult.Success);
        // No provider references this role as its default.
        _mockDefaultRoleChecker.Setup(x => x.CountProvidersUsingRole("role-1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(0);

        var sut = CreateSut();

        // Act
        var result = await sut.Delete("role-1");

        // Assert
        result.Should().Contain("CustomRole").And.Contain("Deleted");
        _mockRoleManager.Verify(x => x.DeleteAsync(role), Times.Once);
        var deleted = RaisedEvents(role).Should().ContainSingle().Which.Should().BeOfType<ApplicationRoleDeletedEventV2>().Subject;
        deleted.RoleId.Should().Be("role-1");
        deleted.Name.Should().Be("CustomRole");
    }

    [Fact]
    public async Task Delete_ShouldThrowAndRecordNothing_WhenDeleteFails()
    {
        // Arrange
        var role = new ApplicationRole("CustomRole") { Id = "role-1" };
        _mockRoleManager.Setup(x => x.FindByIdAsync("role-1")).ReturnsAsync(role);
        _mockUserManager.Setup(x => x.GetUsersInRoleAsync("CustomRole")).ReturnsAsync([]);
        _mockRoleManager.Setup(x => x.DeleteAsync(role))
            .ReturnsAsync(IdentityResult.Failed(new IdentityError { Description = "Concurrency failure." }));
        _mockDefaultRoleChecker.Setup(x => x.CountProvidersUsingRole("role-1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(0);

        var sut = CreateSut();

        // Act
        var act = () => sut.Delete("role-1");

        // Assert
        await act.Should().ThrowAsync<InternalServerException>();
        RaisedEvents(role).Should().BeEmpty("nothing was saved, so nothing may be recorded");
    }

    [Fact]
    public async Task Delete_ShouldThrowConflict_WhenRoleIsAProviderDefault()
    {
        // Arrange — a provider pins this role as its auto-registration default.
        var role = new ApplicationRole("ProjectManager") { Id = "role-pm" };
        _mockRoleManager.Setup(x => x.FindByIdAsync("role-pm")).ReturnsAsync(role);
        _mockUserManager.Setup(x => x.GetUsersInRoleAsync("ProjectManager")).ReturnsAsync([]);
        _mockDefaultRoleChecker.Setup(x => x.CountProvidersUsingRole("role-pm", It.IsAny<CancellationToken>()))
            .ReturnsAsync(2);

        var sut = CreateSut();

        // Act
        var act = () => sut.Delete("role-pm");

        // Assert
        await act.Should().ThrowAsync<ConflictException>()
            .WithMessage("*default registration role*identity provider*");
        _mockRoleManager.Verify(x => x.DeleteAsync(It.IsAny<ApplicationRole>()), Times.Never);
    }

    [Fact]
    public async Task Delete_ShouldThrowNotFound_WhenRoleDoesNotExist()
    {
        // Arrange
        _mockRoleManager.Setup(x => x.FindByIdAsync("missing")).ReturnsAsync((ApplicationRole?)null);

        var sut = CreateSut();

        // Act
        var act = () => sut.Delete("missing");

        // Assert
        await act.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task Delete_ShouldThrowConflict_WhenDeletingDefaultRole()
    {
        // Arrange
        var adminRole = new ApplicationRole(ApplicationRoles.Admin);
        _mockRoleManager.Setup(x => x.FindByIdAsync("admin-id")).ReturnsAsync(adminRole);

        var sut = CreateSut();

        // Act
        var act = () => sut.Delete("admin-id");

        // Assert
        await act.Should().ThrowAsync<ConflictException>()
            .WithMessage("*Not allowed to delete*Admin*");
    }

    [Fact]
    public async Task Delete_ShouldThrowConflict_WhenRoleHasUsers()
    {
        // Arrange
        var role = new ApplicationRole("CustomRole");
        _mockRoleManager.Setup(x => x.FindByIdAsync("role-1")).ReturnsAsync(role);
        _mockUserManager.Setup(x => x.GetUsersInRoleAsync("CustomRole"))
            .ReturnsAsync([new() { Id = "user-1" }]);

        var sut = CreateSut();

        // Act
        var act = () => sut.Delete("role-1");

        // Assert
        await act.Should().ThrowAsync<ConflictException>()
            .WithMessage("*currently assigned to users*");
    }

    #endregion

    #region UpdatePermissions - refusals

    [Fact]
    public async Task UpdatePermissions_RefusesAPermissionTheCatalogDoesNotDefine()
    {
        // Arrange
        var role = new ApplicationRole("Custom") { Id = "role-custom" };
        _mockRoleManager.Setup(x => x.FindByIdAsync(role.Id)).ReturnsAsync(role);
        var sut = CreateSut();

        // Act
        var result = await sut.UpdatePermissions(
            new UpdateRolePermissionsCommand(role.Id, ["Permissions.Users.View", "Permissions.RoleClaims.Update"]), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("Permissions.RoleClaims.Update").And.NotContain("Permissions.Users.View");
        RaisedEvents(role).Should().BeEmpty();
    }

    [Fact]
    public async Task UpdatePermissions_Refuses_WhenTheRoleIsWhatMakesTheOnlyAdministratorOne()
    {
        // Arrange — the administrator holds every permission through a role of the organisation's own, not Admin.
        var admin = new ApplicationRole(ApplicationRoles.Admin) { Id = "role-admin" };
        var fullAccess = new ApplicationRole("Full Access") { Id = "role-full" };
        var every = ApplicationPermissions.Admin.Select(p => p.Name).ToArray();
        _mockRoleManager.Setup(x => x.FindByIdAsync(fullAccess.Id)).ReturnsAsync(fullAccess);
        _mockRoleManager.Setup(x => x.Roles).Returns(new[] { admin, fullAccess }.AsQueryable().BuildMockDbSet().Object);
        _mockRoleManager.Setup(x => x.GetClaimsAsync(fullAccess))
            .ReturnsAsync([.. every.Select(p => new Claim(ApplicationClaims.Permission, p))]);
        _mockUserManager.Setup(x => x.GetUsersInRoleAsync("Full Access"))
            .ReturnsAsync([new ApplicationUser { Id = "only-admin", IsActive = true }]);
        var sut = CreateSut();

        // Act
        var result = await sut.UpdatePermissions(
            new UpdateRolePermissionsCommand(fullAccess.Id, [.. every.Skip(1)]), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("holds every permission");
        RaisedEvents(fullAccess).Should().BeEmpty();
    }

    [Theory]
    [InlineData("Permissions.PrivilegedUsers.Manage")]
    [InlineData("Permissions.EmployeeTimeAway.Manage")]
    public async Task UpdatePermissions_RefusesAPermissionNotForEveryone_WhenTheRoleIsAProvidersDefaultRole(string permission)
    {
        // Arrange
        var role = new ApplicationRole("Contributor") { Id = "role-default" };
        _mockRoleManager.Setup(x => x.FindByIdAsync(role.Id)).ReturnsAsync(role);
        _mockDefaultRoleChecker.Setup(x => x.CountProvidersUsingRole(role.Id, It.IsAny<CancellationToken>())).ReturnsAsync(1);
        var sut = CreateSut();

        // Act
        var result = await sut.UpdatePermissions(
            new UpdateRolePermissionsCommand(role.Id, ["Permissions.Users.View", permission]), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("default role");
        RaisedEvents(role).Should().BeEmpty();
    }

    #endregion
}
