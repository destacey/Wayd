using Moq;
using NodaTime;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.Requests.Organization;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Tests.Data;
using Wayd.Organization.Application.Teams.Queries;
using Wayd.Organization.Application.Tests.Infrastructure;
using Wayd.Organization.Domain.Models;
using Wayd.Organization.Domain.Tests.Data;

namespace Wayd.Organization.Application.Tests.Sut.Teams.Queries;

public sealed class GetCurrentTeamOwnersQueryHandlerTests : IDisposable
{
    private static readonly LocalDate Start = BusinessTree.Start;
    private static readonly LocalDate Closed = Start.PlusDays(30);
    private static readonly LocalDate Today = Start.PlusDays(60);

    private readonly FakeOrganizationDbContext _dbContext = new();
    private readonly TeamOwnerTestHarness _owners;
    private readonly GetCurrentTeamOwnersQueryHandler _handler;
    private readonly Team _team;
    private readonly TeamOfTeams _parent;

    public GetCurrentTeamOwnersQueryHandlerTests()
    {
        _owners = new(_dbContext);
        var dispatcher = new Mock<IDispatcher>();
        dispatcher
            .Setup(d => d.Send(It.IsAny<GetTeamOwnersQuery>(), It.IsAny<CancellationToken>()))
            .Returns((GetTeamOwnersQuery query, CancellationToken ct) => _owners.OwnersHandler.Handle(query, ct));
        _handler = new(_dbContext, dispatcher.Object);

        _team = new TeamFaker(Start).Generate();
        _parent = new TeamOfTeamsFaker(Start).Generate();
        _dbContext.AddTeam(_team);
        _dbContext.AddTeamOfTeams(_parent);
    }

    public void Dispose() => _dbContext.Dispose();

    private void Join(LocalDate? end) =>
        _team.AddTeamMembership(_parent, new MembershipDateRange(Start, end), EventActor.System, BusinessTree.Now).IsSuccess.Should().BeTrue();

    private void Close(BaseTeam team)
    {
        var args = TeamDeactivatableArgs.Create(Closed, EventActor.System, BusinessTree.Now);
        (team is Team t ? t.Deactivate(args) : ((TeamOfTeams)team).Deactivate(args)).IsSuccess.Should().BeTrue();
    }

    private async Task<Guid?> OwnerId()
    {
        var owners = await _handler.Handle(new GetCurrentTeamOwnersQuery([_team.Id], Today), TestContext.Current.CancellationToken);
        return owners?.ByTeam[_team.Id].Id;
    }

    [Fact]
    public async Task Handle_AClosedTeam_HasTheOwnerItsLastParentHasToday()
    {
        // Arrange — the parent changed hands after the team closed
        Join(Closed);
        Close(_team);
        _owners.SetOwner(_parent.Id, _owners.Apac, Closed.PlusDays(10));

        // Act
        var owner = await OwnerId();

        // Assert
        owner.Should().Be(_owners.Apac.Id);
    }

    [Fact]
    public async Task Handle_WhenEveryTeamAboveHasClosed_HasTheOwnerOfTheTopmostOnItsLastDay()
    {
        // Arrange — an owner recorded from a day after the parent closed never owned it while it was open
        Join(Closed);
        Close(_team);
        Close(_parent);
        _owners.SetOwner(_parent.Id, _owners.Emea, Closed.PlusDays(1));

        // Act
        var owner = await OwnerId();

        // Assert
        owner.Should().Be(_owners.Tree.Root.Id);
    }

    [Fact]
    public async Task Handle_AnOpenTeamThatLeftItsParent_HasItsOwnOwner()
    {
        // Arrange
        Join(Closed);
        _owners.SetOwner(_parent.Id, _owners.Apac, Start);
        _owners.SetOwner(_team.Id, _owners.Emea, Start);

        // Act
        var owner = await OwnerId();

        // Assert
        owner.Should().Be(_owners.Emea.Id);
    }

    [Fact]
    public async Task Handle_WhileTheFeatureIsOff_ReturnsNull()
    {
        // Arrange
        _owners.SetFeature(false);

        // Act
        var owner = await OwnerId();

        // Assert
        owner.Should().BeNull();
    }
}
