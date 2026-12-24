using NodaTime;
using NodaTime.Testing;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Models.Organizations;
using Wayd.Organization.Domain.Models;
using Wayd.Organization.Application.Tests.Infrastructure;
using Wayd.Organization.Application.TeamsOfTeams.Queries;
using Wayd.Organization.Domain.Tests.Data;
using Wayd.Tests.Shared;

namespace Wayd.Organization.Application.Tests.Sut.TeamsOfTeams.Queries;

public class GetTeamOfTeamsListQueryHandlerTests
{
    private static readonly LocalDate ActiveDate = new(2025, 1, 1);

    // 1 June in UTC, still 31 May in the system zone.
    private static readonly Instant Now = Instant.FromUtc(2026, 6, 1, 5, 0);

    private readonly FakeOrganizationDbContext _dbContext = new();
    private readonly TeamOwnerTestHarness _owners;
    private readonly GetTeamOfTeamsListQueryHandler _handler;

    public GetTeamOfTeamsListQueryHandlerTests()
    {
        _owners = new(_dbContext);
        _handler = new GetTeamOfTeamsListQueryHandler(
            _dbContext,
            new TestingSystemCalendar(new TestingDateTimeProvider(new FakeClock(Now))),
            _owners.Reader);
    }

    [Fact]
    public async Task Handle_ParentMembershipStartingOnTheUtcDay_IsNotShownUntilThatDayInTheSystemZone()
    {
        // Arrange
        var child = new TeamOfTeamsFaker(ActiveDate).Generate();
        var parent = new TeamOfTeamsFaker(ActiveDate).Generate();
        _dbContext.AddTeamOfTeams(child);
        _dbContext.AddTeamOfTeams(parent);
        child.AddTeamMembership(parent, new MembershipDateRange(new LocalDate(2026, 6, 1), null), EventActor.System, Now).IsSuccess.Should().BeTrue();

        // Act
        var result = await _handler.Handle(new GetTeamOfTeamsListQuery(), TestContext.Current.CancellationToken);

        // Assert
        result.Single(t => t.Id == child.Id).TeamOfTeams.Should().BeNull();
    }

    [Fact]
    public async Task Handle_ShowsEachOnesOwnerToday()
    {
        // Arrange
        var owned = new TeamOfTeamsFaker(ActiveDate).Generate();
        var unowned = new TeamOfTeamsFaker(ActiveDate).Generate();
        _dbContext.AddTeamOfTeams([owned, unowned]);
        _owners.SetOwner(owned.Id, _owners.Emea, new LocalDate(2026, 5, 31));

        // Act
        var result = await _handler.Handle(new GetTeamOfTeamsListQuery(), TestContext.Current.CancellationToken);

        // Assert
        result.Single(t => t.Id == owned.Id).Owner!.Organization.Code.Should().Be("EMEA");
        result.Single(t => t.Id == unowned.Id).Owner!.Organization.Code.Should().Be("COMPANY");
    }
}
