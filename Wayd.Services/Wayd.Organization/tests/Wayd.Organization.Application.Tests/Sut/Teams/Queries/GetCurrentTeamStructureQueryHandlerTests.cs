using NodaTime;
using Wayd.Common.Application.Requests.Organization;
using Wayd.Common.Domain.Events;
using Wayd.Organization.Application.Teams.Queries;
using Wayd.Organization.Application.Tests.Infrastructure;
using Wayd.Organization.Domain.Models;
using Wayd.Organization.Domain.Tests.Data;

namespace Wayd.Organization.Application.Tests.Sut.Teams.Queries;

public sealed class GetCurrentTeamStructureQueryHandlerTests : IDisposable
{
    private static readonly LocalDate ActiveDate = new(2025, 1, 1);
    private static readonly LocalDate From = new(2026, 7, 1);
    private static readonly LocalDate To = new(2026, 9, 30);
    private static readonly LocalDate Today = new(2026, 11, 29);
    private static readonly LocalDate Moved = new(2026, 8, 15);
    private static readonly Instant Timestamp = Instant.FromUtc(2025, 1, 1, 0, 0);

    private readonly FakeOrganizationDbContext _dbContext = new();
    private readonly GetCurrentTeamStructureQueryHandler _handler;

    public GetCurrentTeamStructureQueryHandlerTests()
    {
        _handler = new GetCurrentTeamStructureQueryHandler(_dbContext);
    }

    public void Dispose() => _dbContext.Dispose();

    private Team NewTeam()
    {
        var team = new TeamFaker(ActiveDate).Generate();
        _dbContext.AddTeam(team);
        return team;
    }

    private TeamOfTeams NewTeamOfTeams()
    {
        var teamOfTeams = new TeamOfTeamsFaker(ActiveDate).Generate();
        _dbContext.AddTeamOfTeams(teamOfTeams);
        return teamOfTeams;
    }

    private static void Join(BaseTeam child, TeamOfTeams parent, LocalDate start, LocalDate? end = null) =>
        child.AddTeamMembership(parent, new MembershipDateRange(start, end), EventActor.System, Timestamp).IsSuccess.Should().BeTrue();

    private static void Close(Team team, LocalDate lastDay) =>
        team.Deactivate(TeamDeactivatableArgs.Create(lastDay, EventActor.System, Timestamp)).IsSuccess.Should().BeTrue();

    private async Task<TeamStructure?> Beneath(Guid teamId) =>
        await _handler.Handle(new GetCurrentTeamStructureQuery(teamId, From, To, Today), TestContext.Current.CancellationToken);

    [Fact]
    public async Task Handle_UnknownTeam_ReturnsNull()
    {
        // Act
        var result = await Beneath(Guid.NewGuid());

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public async Task Handle_ATeamThatMoved_IsOnlyBeneathItsPresentParentOnEveryDay()
    {
        // Arrange
        var first = NewTeamOfTeams();
        var second = NewTeamOfTeams();
        var mover = NewTeam();
        Join(mover, first, ActiveDate, Moved.PlusDays(-1));
        Join(mover, second, Moved);

        // Act
        var beneathFirst = await Beneath(first.Id);
        var beneathSecond = await Beneath(second.Id);

        // Assert
        beneathFirst!.Teams.Select(t => t.Id).Should().Equal(first.Id);
        beneathSecond!.Teams.Select(t => t.Id).Should().BeEquivalentTo([second.Id, mover.Id]);
        beneathSecond.Memberships.Should().Equal(new TeamStructureMembership(mover.Id, second.Id, LocalDate.MinIsoValue, null));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(20)]
    public async Task Handle_AClosedTeam_StaysBeneathTheLastParentItHad(int daysBetweenLeavingAndClosing)
    {
        // Arrange
        var first = NewTeamOfTeams();
        var last = NewTeamOfTeams();
        var closed = NewTeam();
        var left = new LocalDate(2026, 9, 1);
        Join(closed, first, ActiveDate, Moved.PlusDays(-1));
        Join(closed, last, Moved, left);
        Close(closed, left.PlusDays(daysBetweenLeavingAndClosing));

        // Act
        var beneathFirst = await Beneath(first.Id);
        var beneathLast = await Beneath(last.Id);

        // Assert
        beneathFirst!.Memberships.Should().BeEmpty();
        beneathLast!.Memberships.Select(m => m.ChildId).Should().Equal(closed.Id);
    }

    [Fact]
    public async Task Handle_AnOpenTeamThatLeft_OrHasYetToJoin_IsNotBeneathTheParent()
    {
        // Arrange
        var root = NewTeamOfTeams();
        Join(NewTeam(), root, ActiveDate, Moved);
        Join(NewTeam(), root, Today.PlusDays(1));

        // Act
        var result = await Beneath(root.Id);

        // Assert
        result!.Teams.Select(t => t.Id).Should().Equal(root.Id);
    }

    [Fact]
    public async Task Handle_IncludesEveryLevel()
    {
        // Arrange
        var root = NewTeamOfTeams();
        var middle = NewTeamOfTeams();
        var leaf = NewTeam();
        Join(middle, root, ActiveDate);
        Join(leaf, middle, ActiveDate);

        // Act
        var result = await Beneath(root.Id);

        // Assert
        result!.Teams.Select(t => t.Id).Should().BeEquivalentTo([root.Id, middle.Id, leaf.Id]);
    }
}
