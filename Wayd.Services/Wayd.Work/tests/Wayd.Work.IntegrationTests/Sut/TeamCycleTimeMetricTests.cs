using Moq;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.Requests.Organization;
using Wayd.Common.Domain.Kpis;
using Wayd.Common.Domain.StatusWorkflows.Enums;
using Wayd.Tests.Shared;
using Wayd.Work.Application.WorkTeams.Kpis;
using Wayd.Work.IntegrationTests.Infrastructure;

namespace Wayd.Work.IntegrationTests.Sut;

/// <summary>
/// Runs against real SQL Server because <see cref="TeamCycleTimeMetric.LastChanged"/> reads the audit shadow column
/// and filters on the work type's tier through navigations, neither of which the fakes can do.
/// </summary>
[Collection(SqlServerTestCollection.Name)]
public sealed class TeamCycleTimeMetricTests(SqlServerDbContextFixture fixture)
{
    private static readonly KpiPeriod FirstWeek = new(new LocalDate(2026, 9, 1), new LocalDate(2026, 9, 7));
    private static readonly KpiPeriod SecondWeek = new(new LocalDate(2026, 9, 8), new LocalDate(2026, 9, 14));
    private static readonly KpiPeriod Quiet = new(new LocalDate(2026, 8, 1), new LocalDate(2026, 8, 7));

    private readonly SqlServerDbContextFixture _fixture = fixture;

    private TeamCycleTimeMetric Metric(Guid teamId, string timeZone = "UTC")
    {
        var dispatcher = new Mock<IDispatcher>();
        dispatcher
            .Setup(d => d.Send(It.Is<GetTeamTimeZoneHistoryQuery>(q => q.TeamId == teamId), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new TeamTimeZonePeriod(new LocalDate(2026, 1, 1), null, timeZone)]);
        var calendar = new TestingSystemCalendar(new TestingDateTimeProvider(ForecastSeeder.Now.ToDateTimeUtc()), "UTC");

        return new TeamCycleTimeMetric(_fixture.CreateContext(), dispatcher.Object, calendar);
    }

    [Fact]
    public async Task LastChanged_ShouldBeTheLatestWriteToTheTeamsRequirementItemsDoneInEachPeriod()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var seeder = new ForecastSeeder(_fixture);
        await seeder.Reset(cancellationToken);
        var (teamId, _) = await seeder.AddTeam(cancellationToken);
        var (otherTeamId, _) = await seeder.AddTeam(cancellationToken);

        var early = await seeder.AddItem(teamId, cancellationToken, StatusCategory.Done, done: Instant.FromUtc(2026, 9, 2, 10, 0));
        var late = await seeder.AddItem(teamId, cancellationToken, StatusCategory.Done, done: Instant.FromUtc(2026, 9, 5, 10, 0));
        var reopened = await seeder.AddItem(teamId, cancellationToken, StatusCategory.Active, done: Instant.FromUtc(2026, 9, 10, 10, 0));
        var epic = await seeder.AddItem(teamId, cancellationToken, StatusCategory.Done, epic: true, done: Instant.FromUtc(2026, 9, 10, 10, 0));
        var elsewhere = await seeder.AddItem(otherTeamId, cancellationToken, StatusCategory.Done, done: Instant.FromUtc(2026, 9, 11, 10, 0));

        await seeder.StampLastWrite(early.Id, Instant.FromUtc(2026, 9, 20, 8, 0), cancellationToken);
        await seeder.StampLastWrite(late.Id, Instant.FromUtc(2026, 9, 18, 8, 0), cancellationToken);
        await seeder.StampLastWrite(reopened.Id, Instant.FromUtc(2026, 9, 15, 8, 0), cancellationToken);
        await seeder.StampLastWrite(epic.Id, Instant.FromUtc(2026, 9, 21, 8, 0), cancellationToken);
        await seeder.StampLastWrite(elsewhere.Id, Instant.FromUtc(2026, 9, 21, 8, 0), cancellationToken);

        // Act
        var changed = await Metric(teamId).LastChanged(teamId, [FirstWeek, SecondWeek, Quiet], cancellationToken);

        // Assert
        changed.Should().Equal(
            Instant.FromUtc(2026, 9, 20, 8, 0),
            Instant.FromUtc(2026, 9, 15, 8, 0),
            null);
    }

    [Fact]
    public async Task LastChanged_ShouldCountAPeriodsDays_InTheTeamsZone()
    {
        // Arrange — 3 am UTC on 8 September is still 7 September in Chicago
        var cancellationToken = TestContext.Current.CancellationToken;
        var seeder = new ForecastSeeder(_fixture);
        await seeder.Reset(cancellationToken);
        var (teamId, _) = await seeder.AddTeam(cancellationToken);

        var item = await seeder.AddItem(teamId, cancellationToken, StatusCategory.Done, done: Instant.FromUtc(2026, 9, 8, 3, 0));
        await seeder.StampLastWrite(item.Id, Instant.FromUtc(2026, 9, 20, 8, 0), cancellationToken);

        // Act
        var changed = await Metric(teamId, "America/Chicago").LastChanged(teamId, [FirstWeek, SecondWeek], cancellationToken);

        // Assert
        changed.Should().Equal(Instant.FromUtc(2026, 9, 20, 8, 0), null);
    }
}
