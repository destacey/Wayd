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
            ["Permissions.EmployeeTimeAway.Administer"] = ElevationArea.TimeAway,
        });
    }

    [Fact]
    public void PermissionFor_NamesTheOnePermissionOfEveryArea()
    {
        // Act
        var areas = Enum.GetValues<ElevationArea>()
            .Select(a => ApplicationPermissions.ElevationAreaOf(ApplicationPermissions.PermissionFor(a)));

        // Assert
        areas.Should().Equal(Enum.GetValues<ElevationArea>().Cast<ElevationArea?>());
    }
}
