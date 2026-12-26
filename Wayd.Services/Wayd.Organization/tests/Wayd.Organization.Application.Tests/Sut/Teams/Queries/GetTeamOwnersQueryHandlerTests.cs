using AwesomeAssertions;
using NodaTime;
using Wayd.Common.Application.Requests.Organization;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Tests.Data;
using Wayd.Organization.Application.Tests.Infrastructure;
using Wayd.Organization.Domain.Models;
using Wayd.Organization.Domain.Tests.Data;

namespace Wayd.Organization.Application.Tests.Sut.Teams.Queries;

public sealed class GetTeamOwnersQueryHandlerTests : IDisposable
{
    private static readonly LocalDate _start = BusinessTree.Start;
    private static readonly LocalDate _joined = BusinessTree.Start.PlusDays(30);
    private static readonly LocalDate _end = BusinessTree.Start.PlusDays(60);

    private readonly FakeOrganizationDbContext _dbContext = new();
    private readonly TeamOwnerTestHarness _owners;
    private readonly Team _team;

    public GetTeamOwnersQueryHandlerTests()
    {
        _owners = new(_dbContext);
        _team = new TeamFaker(_start).Generate();
        _dbContext.AddTeam(_team);
        _owners.SetOwner(_team.Id, _owners.Emea, _start);
    }

    public void Dispose() => _dbContext.Dispose();

    [Fact]
    public async Task Handle_SplitsTheDaysWhereATeamJoinsATeamOfTeamsWithAnotherOwner()
    {
        // Arrange
        var parent = new TeamOfTeamsFaker(_start).Generate();
        _dbContext.AddTeamOfTeams(parent);
        _owners.SetOwner(parent.Id, _owners.Apac, _start);
        _team.AddTeamMembership(parent, new MembershipDateRange(_joined, null), EventActor.System, BusinessTree.Now).IsSuccess.Should().BeTrue();

        // Act
        var owners = await _owners.OwnersHandler.Handle(new GetTeamOwnersQuery([_team.Id], _start, _end), TestContext.Current.CancellationToken);

        // Assert
        owners!.Of(_team.Id).Select(p => (p.OrganizationId, p.Start, p.End)).Should().Equal(
            (_owners.Emea.Id, _start, _joined.PlusDays(-1)), (_owners.Apac.Id, _joined, _end));
    }

    [Fact]
    public async Task Handle_WhileTheFeatureIsOff_ReturnsNull()
    {
        // Arrange
        _owners.SetFeature(false);

        // Act
        var owners = await _owners.OwnersHandler.Handle(new GetTeamOwnersQuery([_team.Id], _start, _end), TestContext.Current.CancellationToken);

        // Assert
        owners.Should().BeNull();
    }
}
