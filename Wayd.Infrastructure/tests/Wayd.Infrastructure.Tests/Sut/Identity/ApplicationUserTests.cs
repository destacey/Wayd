using Wayd.Common.Application.Identity;
using Wayd.Common.Domain.Authorization;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Events.Identity;
using Wayd.Common.Domain.Identity;
using Wayd.Common.Domain.Interfaces;
using Wayd.Infrastructure.Identity;

namespace Wayd.Infrastructure.Tests.Sut.Identity;

public sealed class ApplicationUserTests
{
    private static readonly EventActor Actor = EventActor.User("admin-1");
    private static readonly Instant Now = Instant.FromUtc(2026, 9, 25, 12, 0);

    private static ApplicationUser CreateUser() => new()
    {
        FirstName = "Avery",
        LastName = "Quinn",
        Email = "avery@acme.example",
        PhoneNumber = "555-0100",
        IsActive = true,
        LoginProvider = LoginProviders.MicrosoftEntraId,
    };

    private static IReadOnlyCollection<DomainEvent> RaisedEvents(IEntity entity) => entity.DomainEvents;

    [Fact]
    public void UpdateDetails_ShouldRaiseDetailsUpdated_WhenAFieldChanges()
    {
        // Arrange
        var user = CreateUser();

        // Act
        user.UpdateDetails("Avery", "Quinn-Lee", "avery@acme.example", "555-0100", Actor, Now);

        // Assert
        user.LastName.Should().Be("Quinn-Lee");
        var updated = RaisedEvents(user).Should().ContainSingle().Which.Should().BeOfType<ApplicationUserDetailsUpdatedEvent>().Subject;
        updated.UserId.Should().Be(user.Id);
        updated.Actor.Should().Be(Actor);
        updated.Timestamp.Should().Be(Now);
    }

    [Fact]
    public void UpdateDetails_ShouldRaiseNothing_WhenNothingChanges()
    {
        // Arrange
        var user = CreateUser();

        // Act
        user.UpdateDetails("Avery", "Quinn", "avery@acme.example", "555-0100", Actor, Now);

        // Assert
        RaisedEvents(user).Should().BeEmpty();
    }

    [Fact]
    public void ChangeEmployeeLink_ShouldCarryBothEnds()
    {
        // Arrange
        var user = CreateUser();
        var previous = Guid.NewGuid();
        var next = Guid.NewGuid();
        user.EmployeeId = previous;

        // Act
        user.ChangeEmployeeLink(next, Actor, Now);

        // Assert
        user.EmployeeId.Should().Be(next);
        var changed = RaisedEvents(user).Should().ContainSingle().Which.Should().BeOfType<ApplicationUserEmployeeLinkChangedEvent>().Subject;
        changed.PreviousEmployeeId.Should().Be(previous);
        changed.EmployeeId.Should().Be(next);
    }

    [Fact]
    public void ChangeEmployeeLink_ShouldRaiseNothing_WhenTheLinkIsUnchanged()
    {
        // Arrange
        var user = CreateUser();
        user.EmployeeId = Guid.NewGuid();

        // Act
        user.ChangeEmployeeLink(user.EmployeeId, Actor, Now);

        // Assert
        RaisedEvents(user).Should().BeEmpty();
    }

    [Fact]
    public void RecordRolesChange_ShouldCarryTheChangeAndTheSetAfterwards()
    {
        // Arrange
        var user = CreateUser();

        // Act
        user.RecordRolesChange(["role-b", "role-a"], ["role-c", "role-a"], Actor, Now);

        // Assert
        var changed = RaisedEvents(user).Should().ContainSingle().Which.Should().BeOfType<ApplicationUserRolesChangedEvent>().Subject;
        changed.Added.Should().Equal("role-c");
        changed.Removed.Should().Equal("role-b");
        changed.Roles.Should().Equal("role-a", "role-c");
    }

    [Fact]
    public void RecordRolesChange_ShouldRaiseNothing_WhenTheSetsHoldTheSameRoles()
    {
        // Arrange
        var user = CreateUser();

        // Act
        user.RecordRolesChange(["role-a", "role-b"], ["role-b", "role-a"], Actor, Now);

        // Assert
        RaisedEvents(user).Should().BeEmpty();
    }

    [Fact]
    public void Activate_ShouldRaiseNothing_WhenAlreadyActive()
    {
        // Arrange
        var user = CreateUser();

        // Act
        user.Activate(Actor, Now);

        // Assert
        RaisedEvents(user).Should().BeEmpty();
    }

    [Fact]
    public void Deactivate_ShouldRaiseDeactivated_WhenActive()
    {
        // Arrange
        var user = CreateUser();

        // Act
        user.Deactivate(Actor, Now);

        // Assert
        user.IsActive.Should().BeFalse();
        RaisedEvents(user).Should().ContainSingle().Which.Should().BeOfType<ApplicationUserDeactivatedEvent>();
    }

    [Fact]
    public void CancelTenantMigration_ShouldRaiseNothing_WhenNothingIsStaged()
    {
        // Arrange
        var user = CreateUser();

        // Act
        user.CancelTenantMigration(Actor, Now);

        // Assert
        RaisedEvents(user).Should().BeEmpty();
    }

    [Fact]
    public void CompleteTenantMigration_ShouldClearTheStagedMigration()
    {
        // Arrange
        var user = CreateUser();
        user.StageTenantMigration("tenant-b", Actor, Now);
        user.ClearDomainEvents();

        // Act
        user.CompleteTenantMigration("tenant-b", EventActor.System, Now);

        // Assert
        user.PendingMigrationTenantId.Should().BeNull();
        user.PendingMigrationStagedAt.Should().BeNull();
        RaisedEvents(user).Should().ContainSingle().Which.Should().BeOfType<ApplicationUserTenantMigrationCompletedEvent>()
            .Which.TenantId.Should().Be("tenant-b");
    }

    [Fact]
    public void StageProviderMigration_ShouldRestartTheClock_WhenTheSameTargetIsStagedAgain()
    {
        // Arrange
        var user = CreateUser();
        user.PendingMigrationProviderId = "Acme-Okta";
        user.PendingProviderMigrationStagedAt = Now - Duration.FromDays(20);

        // Act
        user.StageProviderMigration("Acme-Okta", Actor, Now);

        // Assert
        user.PendingProviderMigrationStagedAt.Should().Be(Now);
        RaisedEvents(user).Should().ContainSingle().Which.Should().BeOfType<ApplicationUserProviderMigrationStagedEvent>();
    }

    [Fact]
    public void StageProviderMigration_ShouldRecordWhenItWasStaged()
    {
        // Arrange
        var user = CreateUser();

        // Act
        user.StageProviderMigration("Acme-Okta", Actor, Now);

        // Assert
        user.PendingMigrationProviderId.Should().Be("Acme-Okta");
        user.PendingProviderMigrationStagedAt.Should().Be(Now);
    }

    [Fact]
    public void CompleteProviderMigration_ShouldCarryBothProviders()
    {
        // Arrange
        var user = CreateUser();
        user.PendingMigrationProviderId = "Acme-Okta";

        // Act
        user.CompleteProviderMigration("Acme-Okta", EventActor.System, Now);

        // Assert
        user.LoginProvider.Should().Be("Acme-Okta");
        user.PendingMigrationProviderId.Should().BeNull();
        user.PendingProviderMigrationStagedAt.Should().BeNull();
        var completed = RaisedEvents(user).Should().ContainSingle().Which.Should().BeOfType<ApplicationUserProviderMigrationCompletedEvent>().Subject;
        completed.FromProvider.Should().Be(LoginProviders.MicrosoftEntraId);
        completed.ToProvider.Should().Be("Acme-Okta");
    }

    [Fact]
    public void CompleteProviderMigration_ShouldDropATemporaryPassword_ThatOnlyTheLocalAccountHad()
    {
        // Arrange — converted to local with a temporary password, then moved to an identity provider before changing it
        var user = CreateUser();
        user.MustChangePassword = true;
        user.TemporaryPasswordSetAt = Now;
        user.PendingMigrationProviderId = "Acme-Okta";

        // Act
        user.CompleteProviderMigration("Acme-Okta", EventActor.System, Now);

        // Assert
        user.MustChangePassword.Should().BeFalse();
        user.TemporaryPasswordSetAt.Should().BeNull();
    }

    [Fact]
    public void ConvertToLocalAccount_ShouldRecordWhenTheTemporaryPasswordWasSet()
    {
        // Arrange
        var user = CreateUser();

        // Act
        user.ConvertToLocalAccount(Actor, Now);

        // Assert
        user.MustChangePassword.Should().BeTrue();
        user.TemporaryPasswordSetAt.Should().Be(Now);
    }

    [Fact]
    public void ResetPassword_ShouldEndTheLockout_WhenAskedTo()
    {
        // Arrange
        var user = CreateUser();
        user.LockoutEnd = DateTimeOffset.UtcNow.AddMinutes(10);
        user.AccessFailedCount = 5;

        // Act
        user.ResetPassword(endLockout: true, Actor, Now);

        // Assert
        user.MustChangePassword.Should().BeTrue();
        user.LockoutEnd.Should().BeNull();
        user.AccessFailedCount.Should().Be(0);
        RaisedEvents(user).Should().ContainSingle().Which.Should().BeOfType<ApplicationUserPasswordResetEvent>()
            .Which.ClearedLockout.Should().BeTrue();
    }

    [Fact]
    public void RecordLockout_ShouldCarryWhenTheLockoutEnds()
    {
        // Arrange
        var user = CreateUser();
        var lockoutEnd = new DateTimeOffset(2026, 9, 25, 12, 15, 0, TimeSpan.Zero);
        user.LockoutEnd = lockoutEnd;

        // Act
        user.RecordLockout(EventActor.System, Now);

        // Assert
        RaisedEvents(user).Should().ContainSingle().Which.Should().BeOfType<ApplicationUserLockedOutEvent>()
            .Which.LockedUntil.Should().Be(Instant.FromDateTimeOffset(lockoutEnd));
    }

    [Fact]
    public void RecordLockout_ShouldRaiseNothing_WhenNotLockedOut()
    {
        // Arrange
        var user = CreateUser();

        // Act
        user.RecordLockout(EventActor.System, Now);

        // Assert
        RaisedEvents(user).Should().BeEmpty();
    }

    [Fact]
    public void RecordSignIn_ShouldCarryTheProviderSignedInWith()
    {
        // Arrange
        var user = CreateUser();

        // Act
        user.RecordSignIn("Acme-Okta", Actor, Now);

        // Assert
        var signedIn = RaisedEvents(user).Should().ContainSingle().Which.Should().BeOfType<ApplicationUserSignedInEvent>().Subject;
        signedIn.UserId.Should().Be(user.Id);
        signedIn.LoginProvider.Should().Be("Acme-Okta");
        signedIn.Actor.Should().Be(Actor);
        signedIn.Timestamp.Should().Be(Now);
    }

    [Fact]
    public void RecordConnectedApplicationApproval_ShouldCarryTheClientAndTheAccessGranted()
    {
        // Arrange
        var user = CreateUser();

        // Act
        user.RecordConnectedApplicationApproval("https://agent.acme.example/client.json", TokenScope.Read, Actor, Now);

        // Assert
        var approved = RaisedEvents(user).Should().ContainSingle().Which.Should().BeOfType<ApplicationUserConnectedApplicationApprovedEvent>().Subject;
        approved.UserId.Should().Be(user.Id);
        approved.ClientId.Should().Be("https://agent.acme.example/client.json");
        approved.Scope.Should().Be(TokenScope.Read);
        approved.Actor.Should().Be(Actor);
        approved.Timestamp.Should().Be(Now);
    }

    [Fact]
    public void ConvertToLocalAccount_ShouldRecordTheCanceledMigrationFirst_WhenOneIsStaged()
    {
        // Arrange
        var user = CreateUser();
        user.PendingMigrationProviderId = "Acme-Okta";

        // Act
        user.ConvertToLocalAccount(Actor, Now);

        // Assert
        user.LoginProvider.Should().Be(LoginProviders.Wayd);
        user.MustChangePassword.Should().BeTrue();
        user.PendingMigrationProviderId.Should().BeNull();
        RaisedEvents(user).Select(e => e.GetType()).Should().Equal(
            typeof(ApplicationUserProviderMigrationCanceledEvent),
            typeof(ApplicationUserConvertedToLocalAccountEvent));
    }
}
