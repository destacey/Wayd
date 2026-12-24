using AwesomeAssertions;
using NodaTime;
using NodaTime.Testing;
using Wayd.Common.Application.Models;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Tests.Data;
using Wayd.Organization.Application.Teams.Queries;
using Wayd.Organization.Application.Tests.Infrastructure;
using Wayd.Organization.Domain.Models;
using Wayd.Organization.Domain.Tests.Data;
using Wayd.Tests.Shared;

namespace Wayd.Organization.Application.Tests.Sut.Teams.Queries;

public sealed class GetOwnedTeamsQueryHandlerTests : IDisposable
{
    private static readonly LocalDate _start = BusinessTree.Start;

    private readonly FakeOrganizationDbContext _dbContext = new();
    private readonly TeamOwnerTestHarness _owners;
    private readonly GetOwnedTeamsQueryHandler _handler;

    public GetOwnedTeamsQueryHandlerTests()
    {
        _owners = new(_dbContext);
        _handler = new(_dbContext, _owners.BusinessOrganizations, _owners.Reader,
            new TestingSystemCalendar(new TestingDateTimeProvider(new FakeClock(BusinessTree.Now))));
    }

    public void Dispose() => _dbContext.Dispose();

    private Team AddTeam(string name)
    {
        var team = new TeamFaker(_start).WithName(name).Generate();
        _dbContext.AddTeam(team);
        return team;
    }

    [Fact]
    public async Task Handle_GivesTheTopOfEachGraphItOwns_ByName()
    {
        // Arrange — two of EMEA's own, one beneath the second, and one of APAC's
        var solo = AddTeam("Zebra");
        var top = new TeamOfTeamsFaker(_start).WithName("Alpha").Generate();
        _dbContext.AddTeamOfTeams(top);
        AddTeam("Beneath").AddTeamMembership(top, new MembershipDateRange(_start, null), EventActor.System, BusinessTree.Now).IsSuccess.Should().BeTrue();
        var other = AddTeam("Other");
        _owners.SetOwner(solo.Id, _owners.Emea, _start);
        _owners.SetOwner(top.Id, _owners.Emea, _start);
        _owners.SetOwner(other.Id, _owners.Apac, _start);

        // Act
        var teams = await _handler.Handle(new GetOwnedTeamsQuery(new IdOrKey(_owners.Emea.Id.ToString())), TestContext.Current.CancellationToken);

        // Assert
        teams!.Select(t => (t.Id, t.Name, t.Type, t.IsOwnerSet)).Should().Equal(
            (top.Id, "Alpha", "Team of Teams", true), (solo.Id, "Zebra", "Team", true));
    }

    [Fact]
    public async Task Handle_GivesTheRootTheGraphsNobodySetAnOwnerFor()
    {
        // Arrange
        var unowned = AddTeam("Unowned");
        _owners.SetOwner(AddTeam("Owned").Id, _owners.Emea, _start);

        // Act
        var teams = await _handler.Handle(
            new GetOwnedTeamsQuery(new IdOrKey(_owners.Tree.Root.Key.ToString())), TestContext.Current.CancellationToken);

        // Assert
        var team = teams.Should().ContainSingle().Subject;
        team.Id.Should().Be(unowned.Id);
        team.IsOwnerSet.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_LeavesOutAnInactiveTeam()
    {
        // Arrange
        var team = AddTeam("Closed");
        _owners.SetOwner(team.Id, _owners.Emea, _start);
        team.Deactivate(TeamDeactivatableArgs.Create(new LocalDate(2026, 5, 1), EventActor.System, BusinessTree.Now)).IsSuccess.Should().BeTrue();

        // Act
        var teams = await _handler.Handle(new GetOwnedTeamsQuery(new IdOrKey(_owners.Emea.Id.ToString())), TestContext.Current.CancellationToken);

        // Assert
        teams.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_KeepsAGraph_UntilTheDayItsTopIsDeactivatedFrom()
    {
        // Arrange
        var lastDay = new LocalDate(2027, 3, 31);
        var top = new TeamOfTeamsFaker(_start).WithName("Closing").Generate();
        _dbContext.AddTeamOfTeams(top);
        AddTeam("Beneath").AddTeamMembership(top, new MembershipDateRange(_start, lastDay), EventActor.System, BusinessTree.Now).IsSuccess.Should().BeTrue();
        _owners.SetOwner(top.Id, _owners.Emea, _start);
        top.Deactivate(TeamDeactivatableArgs.Create(lastDay, EventActor.System, BusinessTree.Now)).IsSuccess.Should().BeTrue();

        // Act
        var teams = await _handler.Handle(new GetOwnedTeamsQuery(new IdOrKey(_owners.Emea.Id.ToString())), TestContext.Current.CancellationToken);

        // Assert
        teams.Should().ContainSingle().Which.Id.Should().Be(top.Id);
    }

    [Fact]
    public async Task Handle_IsNull_ForAnUnknownOrganization()
    {
        // Act
        var teams = await _handler.Handle(new GetOwnedTeamsQuery(new IdOrKey(Guid.NewGuid().ToString())), TestContext.Current.CancellationToken);

        // Assert
        teams.Should().BeNull();
    }
}
