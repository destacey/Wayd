using AwesomeAssertions;
using Moq;
using NodaTime;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Domain.Events;
using Wayd.Organization.Application.Teams;
using Wayd.Organization.Application.Tests.Infrastructure;
using Wayd.Organization.Domain;
using Wayd.Organization.Domain.Models;
using Wayd.Organization.Domain.Tests.Data;

namespace Wayd.Organization.Application.Tests.Sut.Teams;

public sealed class TeamOwnershipSubjectTypeTests : IDisposable
{
    private static readonly LocalDate _start = new(2026, 1, 1);
    private static readonly Instant _now = Instant.FromUtc(2026, 6, 1, 0, 0);

    private readonly FakeOrganizationDbContext _dbContext = new();
    private readonly Mock<ICurrentPrincipal> _principal = new();
    private readonly TeamOwnershipSubjectType _sut;

    public TeamOwnershipSubjectTypeTests() => _sut = new(_dbContext, _principal.Object);

    public void Dispose() => _dbContext.Dispose();

    private void Hold(string permission) =>
        _principal.Setup(p => p.HoldsPermission(permission, It.IsAny<CancellationToken>())).ReturnsAsync(true);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Resolve_LetsATeamsUpdaterAssign_AndAViewerOnlyRead(bool canUpdate)
    {
        // Arrange
        var team = new TeamOfTeamsFaker(_start).Generate();
        _dbContext.AddTeamOfTeams(team);
        Hold(TeamAuthorization.ViewPermission);
        if (canUpdate)
            Hold(TeamAuthorization.UpdatePermission);

        // Act
        var access = await _sut.Resolve(team.Id, TestContext.Current.CancellationToken);

        // Assert
        access!.Name.Should().Be(team.Name);
        access.CanAssign.Should().Be(canUpdate);
    }

    [Fact]
    public async Task Resolve_IsNull_WithoutTeamsView_OrForAnUnknownTeam()
    {
        // Arrange
        var team = new TeamFaker(_start).Generate();
        _dbContext.AddTeam(team);
        Hold(TeamAuthorization.UpdatePermission);

        // Act
        var unreadable = await _sut.Resolve(team.Id, TestContext.Current.CancellationToken);
        Hold(TeamAuthorization.ViewPermission);
        var unknown = await _sut.Resolve(Guid.NewGuid(), TestContext.Current.CancellationToken);

        // Assert
        unreadable.Should().BeNull();
        unknown.Should().BeNull();
    }

    [Fact]
    public async Task GetParentPeriods_GivesTheMembershipsThatTouchTheDays_FirstAndLastDayIncluded()
    {
        // Arrange — beneath one parent to the end of March, and another from May
        var team = new TeamFaker(_start).Generate();
        var first = new TeamOfTeamsFaker(_start).Generate();
        var second = new TeamOfTeamsFaker(_start).Generate();
        _dbContext.AddTeam(team);
        LocalDate march31 = new(2026, 3, 31), may1 = new(2026, 5, 1);
        team.AddTeamMembership(first, new MembershipDateRange(_start, march31), EventActor.System, _now).IsSuccess.Should().BeTrue();
        team.AddTeamMembership(second, new MembershipDateRange(may1, null), EventActor.System, _now).IsSuccess.Should().BeTrue();
        async Task<IEnumerable<Guid>> Parents(LocalDate from, LocalDate to) =>
            (await _sut.GetParentPeriods([team.Id], from, to, TestContext.Current.CancellationToken)).Select(p => p.ParentId);

        // Act
        var all = await _sut.GetParentPeriods([team.Id], _start, may1, TestContext.Current.CancellationToken);
        var lastDay = await Parents(march31, march31);
        var between = await Parents(march31.PlusDays(1), may1.PlusDays(-1));
        var firstDay = await Parents(may1, may1);

        // Assert
        all.Select(p => (p.ChildId, p.ParentSubjectType, p.ParentId, p.Start, p.End)).Should().BeEquivalentTo(
        [
            (team.Id, OrganizationOwnershipSubjects.Team, first.Id, (LocalDate?)_start, (LocalDate?)march31),
            (team.Id, OrganizationOwnershipSubjects.Team, second.Id, may1, null),
        ]);
        lastDay.Should().Equal(first.Id);
        between.Should().BeEmpty();
        firstDay.Should().Equal(second.Id);
    }

    [Fact]
    public async Task GetParentPeriods_LeavesOutADeletedMembership()
    {
        // Arrange
        var team = new TeamFaker(_start).Generate();
        var parent = new TeamOfTeamsFaker(_start).Generate();
        _dbContext.AddTeam(team);
        team.AddTeamMembership(parent, new MembershipDateRange(_start, null), EventActor.System, _now).IsSuccess.Should().BeTrue();
        team.ParentMemberships.Single().IsDeleted = true;

        // Act
        var periods = await _sut.GetParentPeriods([team.Id], _start, _start, TestContext.Current.CancellationToken);

        // Assert
        periods.Should().BeEmpty();
    }
}
