using Wayd.Common.Domain.Authorization;

namespace Wayd.Common.Domain.Tests.Sut.Authorization;

/// <summary>
/// Pins where permissions sit in the catalogue. <see cref="ApplicationPermissions.Admin"/> is the set the database
/// seeder gives the Admin role at every startup, so a permission there is one every admin holds.
/// </summary>
public sealed class ApplicationPermissionsTests
{
    [Fact]
    public void RateLimitsElevated_IsGivenToAdmins()
    {
        // Arrange
        const string name = "Permissions.RateLimits.Elevated";

        // Act
        var admin = ApplicationPermissions.Admin.Select(p => p.Name);
        var root = ApplicationPermissions.Root.Select(p => p.Name);

        // Assert
        admin.Should().Contain(name);
        root.Should().NotContain(name);
    }

    [Fact]
    public void Root_IsThePermissionsAnAdministratorIsNotGiven()
    {
        // Act
        var root = ApplicationPermissions.Root.Select(p => p.Name);

        // Assert — a permission added here is one no administrator has until somebody grants it, so it is pinned.
        root.Should().Equal("Permissions.EmployeeTimeAway.Manage");
        ApplicationPermissions.Admin.Select(p => p.Name).Should().NotContain(root);
        ApplicationPermissions.All.Select(p => p.Name).Should().Contain(root);
    }

    [Fact]
    public void Retired_NamesNoPermissionStillInUse()
    {
        // Assert
        ApplicationPermissions.Retired.Should().NotBeEmpty();
        ApplicationPermissions.All.Select(p => p.Name).Should().NotIntersectWith(ApplicationPermissions.Retired);
    }

    [Fact]
    public void Privileged_IsThePermissionsThatChangeOtherPeoplesAccess()
    {
        // Act
        var privileged = ApplicationPermissions.Privileged.Select(p => p.Name);

        // Assert — adding to this list puts every holder out of a user administrator's reach, so it is pinned.
        privileged.Should().BeEquivalentTo(
            "Permissions.Roles.Manage",
            "Permissions.PrivilegedUsers.Manage",
            "Permissions.OidcProviders.Create",
            "Permissions.OidcProviders.Update",
            "Permissions.OidcProviders.Delete");
        ApplicationPermissions.Admin.Select(p => p.Name).Should().Contain(privileged);
    }

    [Fact]
    public void ElevationAreaOf_IsSetOnExactlyThePermissionsThatShowHiddenRecords()
    {
        // Act
        var elevated = ApplicationPermissions.All
            .Where(p => ApplicationPermissions.ElevationAreaOf(p.Name) is not null)
            .ToDictionary(p => p.Name, p => ApplicationPermissions.ElevationAreaOf(p.Name)!.Value);

        // Assert
        elevated.Should().BeEquivalentTo(new Dictionary<string, ElevationArea>
        {
            ["Permissions.Roadmaps.Administer"] = ElevationArea.Roadmaps,
            ["Permissions.StoryMaps.Administer"] = ElevationArea.StoryMaps,
            ["Permissions.PokerSessions.Administer"] = ElevationArea.PlanningPoker,
            ["Permissions.IntakeRequests.Administer"] = ElevationArea.DemandManagement,
        });
    }

    [Fact]
    public void PermissionFor_NamesThePermissionOfEveryAreaButTimeAway()
    {
        // Act
        var withoutOne = Enum.GetValues<ElevationArea>().Where(a => ApplicationPermissions.PermissionFor(a) is null);
        var others = Enum.GetValues<ElevationArea>()
            .Where(a => a != ElevationArea.TimeAway)
            .Select(a => (Area: (ElevationArea?)a, Named: ApplicationPermissions.ElevationAreaOf(ApplicationPermissions.PermissionFor(a)!)));

        // Assert
        withoutOne.Should().Equal(ElevationArea.TimeAway);
        others.Should().OnlyContain(o => o.Area == o.Named);
    }
}
