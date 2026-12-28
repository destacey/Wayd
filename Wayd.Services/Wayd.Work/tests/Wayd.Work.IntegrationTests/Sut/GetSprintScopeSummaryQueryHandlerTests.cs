using Microsoft.EntityFrameworkCore;
using Moq;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.Models;
using Wayd.Common.Application.Requests.Organization;
using Wayd.Common.Application.SystemSettings;
using Wayd.Common.Domain.Enums.Organization;
using Wayd.Common.Domain.Enums.Planning;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Interfaces.Organization;
using Wayd.Common.Domain.Models;
using Wayd.Common.Domain.Models.Organizations;
using Wayd.Common.Domain.Models.Planning.Iterations;
using Wayd.Common.Domain.Settings;
using Wayd.Work.Application.Iterations.Sprints;
using Wayd.Work.Application.WorkItems.Dtos;
using Wayd.Work.Application.WorkItems.Queries;
using Wayd.Work.Domain.Models;
using Wayd.Work.IntegrationTests.Infrastructure;

namespace Wayd.Work.IntegrationTests.Sut;

/// <summary>
/// Runs against real SQL Server because the handler reads history through the same work type tier lookup and
/// workspace navigation as sprint scope, which only a real provider translates.
/// </summary>
[Collection(SqlServerTestCollection.Name)]
public sealed class GetSprintScopeSummaryQueryHandlerTests(SqlServerDbContextFixture fixture)
{
    private const string SystemId = "sprint-scope-summary-test";

    // A sprint with no team is counted in UTC with a one-day grace period: committed at the end of
    // Monday 14 September, ended at the end of Sunday 27 September.
    private static readonly LocalDate SprintStart = new(2026, 9, 14);
    private static readonly LocalDate SprintEnd = new(2026, 9, 27);

    private readonly SqlServerDbContextFixture _fixture = fixture;

    [Fact]
    public async Task Handle_SprintWithHistory_ReturnsTheFullReportsFigures()
    {
        // Arrange — a completed, an added and carried over, a descoped, and a deleted item
        var ct = TestContext.Current.CancellationToken;
        await _fixture.ResetWorkData(ct);
        var workspaceId = await WorkItemHistorySeeder.SeedWorkspace(_fixture, SystemId, "SCOPESUM", ct);
        await WorkItemHistorySeeder.MarkHistoryReadToEnd(_fixture, workspaceId, ct);
        var sprintId = await WorkItemHistorySeeder.SeedSprint(_fixture, SprintStart, SprintEnd, ct);

        var committed = await WorkItemHistorySeeder.SeedWorkItem(_fixture, workspaceId, 1, ct);
        await WorkItemHistorySeeder.SeedPeriod(_fixture, committed, workspaceId, 1, Day(-4), Day(6), sprintId, "Active", ct);
        await WorkItemHistorySeeder.SeedPeriod(_fixture, committed, workspaceId, 2, Day(6), null, sprintId, "Done", ct);

        var added = await WorkItemHistorySeeder.SeedWorkItem(_fixture, workspaceId, 2, ct);
        await WorkItemHistorySeeder.SeedPeriod(_fixture, added, workspaceId, 1, Day(-4), Day(3), null, "Proposed", ct);
        await WorkItemHistorySeeder.SeedPeriod(_fixture, added, workspaceId, 2, Day(3), null, sprintId, "Active", ct);

        var descoped = await WorkItemHistorySeeder.SeedWorkItem(_fixture, workspaceId, 3, ct);
        await WorkItemHistorySeeder.SeedPeriod(_fixture, descoped, workspaceId, 1, Day(-4), Day(4), sprintId, "Active", ct);
        await WorkItemHistorySeeder.SeedPeriod(_fixture, descoped, workspaceId, 2, Day(4), null, null, "Active", ct);

        var deleted = await WorkItemHistorySeeder.SeedWorkItem(_fixture, workspaceId, 4, ct);
        await WorkItemHistorySeeder.SeedPeriod(_fixture, deleted, workspaceId, 1, Day(-4), null, sprintId, "Active", ct);
        await DeleteWorkItem(deleted, ct);

        // Act
        var (summary, scope) = await Handle(sprintId, ct);

        // Assert
        summary.Should().NotBeNull();
        summary!.SprintId.Should().Be(sprintId);
        summary.SizingMethod.Should().Be(SizingMethod.Count);
        summary.EffectiveStart.Should().Be(SprintStart.PlusDays(1).AtMidnight().InUtc().ToInstant());
        summary.EffectiveEnd.Should().Be(SprintEnd.PlusDays(1).AtMidnight().InUtc().ToInstant());
        summary.HistoryIncomplete.Should().BeFalse();
        summary.Totals.Total.Count.Should().Be(3);
        summary.Totals.Committed.Count.Should().Be(2);
        summary.Totals.Added.Count.Should().Be(1);
        summary.Totals.Completed.Count.Should().Be(1);
        summary.Totals.CarriedOver.Count.Should().Be(1);
        summary.Totals.Descoped.Count.Should().Be(1);
        summary.Totals.SayDoCount.Should().Be(0.5);
        summary.Ideal.Should().NotBeEmpty();

        // The two are shown side by side on the sprint page, so every field they share must agree.
        scope.Should().BeEquivalentTo(summary);
    }

    [Fact]
    public async Task Handle_StartedTeamSprintInStoryPoints_ReturnsTheFullReportsFigures()
    {
        // Arrange — read on day 8: one item re-estimated from 5 to 8 then completed, and one of 3 still open
        var ct = TestContext.Current.CancellationToken;
        await _fixture.ResetWorkData(ct);
        var workspaceId = await WorkItemHistorySeeder.SeedWorkspace(_fixture, SystemId, "SCOPESUM", ct);
        await WorkItemHistorySeeder.MarkHistoryReadToEnd(_fixture, workspaceId, ct);
        var started = SprintStart.At(new LocalTime(9, 0)).InUtc().ToInstant();
        var teamId = await SeedTeam(ct);
        var sprintId = await SeedStartedSprint(teamId, started, ct);

        var completed = await WorkItemHistorySeeder.SeedWorkItem(_fixture, workspaceId, 1, ct);
        await WorkItemHistorySeeder.SeedPeriod(_fixture, completed, workspaceId, 1, Day(-4), Day(2), sprintId, "Active", ct, storyPoints: 5);
        await WorkItemHistorySeeder.SeedPeriod(_fixture, completed, workspaceId, 2, Day(2), Day(6), sprintId, "Active", ct, storyPoints: 8);
        await WorkItemHistorySeeder.SeedPeriod(_fixture, completed, workspaceId, 3, Day(6), null, sprintId, "Done", ct, storyPoints: 8);

        var open = await WorkItemHistorySeeder.SeedWorkItem(_fixture, workspaceId, 2, ct);
        await WorkItemHistorySeeder.SeedPeriod(_fixture, open, workspaceId, 1, Day(-4), null, sprintId, "Active", ct, storyPoints: 3);

        var dispatcher = HolidayDispatcher.With();
        dispatcher
            .Setup(d => d.Send(It.Is<GetTeamScheduleHistoryQuery>(q => q.TeamId == teamId), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new TeamSchedulePeriodDto(new LocalDate(2026, 1, 1), null, "UTC", 1, SizingMethod.StoryPoints)]);

        // Act
        var (summary, scope) = await Handle(sprintId, ct, dispatcher.Object, Day(8));

        // Assert
        summary.Should().NotBeNull();
        summary!.HasTeam.Should().BeTrue();
        summary.SizingMethod.Should().Be(SizingMethod.StoryPoints);
        summary.EffectiveStart.Should().Be(started);
        summary.StartIsActual.Should().BeTrue();
        summary.EndIsActual.Should().BeFalse();
        summary.Totals.Committed.Estimate.Should().Be(8);
        summary.Totals.Completed.Estimate.Should().Be(8);
        summary.Totals.Remaining.Estimate.Should().Be(3);
        summary.Totals.Total.Estimate.Should().Be(11);
        summary.Totals.Total.Count.Should().Be(2);
        scope.Should().BeEquivalentTo(summary);
    }

    [Fact]
    public async Task Handle_WorkspaceHistoryNotReadToTheEnd_IsHistoryIncomplete()
    {
        // Arrange — an item in the sprint now, in a workspace whose history has never been read
        var ct = TestContext.Current.CancellationToken;
        await _fixture.ResetWorkData(ct);
        var workspaceId = await WorkItemHistorySeeder.SeedWorkspace(_fixture, SystemId, "SCOPESUM", ct);
        var sprintId = await WorkItemHistorySeeder.SeedSprint(_fixture, SprintStart, SprintEnd, ct);
        var workItemId = await WorkItemHistorySeeder.SeedWorkItem(_fixture, workspaceId, 1, ct);
        await using (var context = _fixture.CreateContext())
        {
            await context.Database.ExecuteSqlAsync(
                $"UPDATE [Work].[WorkItems] SET [IterationId] = {sprintId} WHERE [Id] = {workItemId};", ct);
        }

        // Act
        var (summary, _) = await Handle(sprintId, ct);

        // Assert
        summary.Should().NotBeNull();
        summary!.HistoryIncomplete.Should().BeTrue();
        summary.Totals.Total.Count.Should().Be(0);
    }

    [Fact]
    public async Task Handle_UnknownSprint_ReturnsNull()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;

        // Act
        var (summary, _) = await Handle(Guid.NewGuid(), ct);

        // Assert
        summary.Should().BeNull();
    }

    private static Instant Day(int offset) =>
        SprintStart.PlusDays(offset).At(new LocalTime(12, 0)).InUtc().ToInstant();

    /// <summary>The sprint's summary, and the full scope report it must agree with.</summary>
    private async Task<(SprintScopeSummaryDto? Summary, SprintScopeDto? Scope)> Handle(
        Guid sprintId, CancellationToken ct, IDispatcher? dispatcher = null, Instant? now = null)
    {
        MapsterConfiguration.Ensure();
        await using var accessor = new WaydDbContextAccessor(_fixture);

        var schedulingSettings = new Mock<ISettings<SchedulingSettings>>();
        schedulingSettings.Setup(s => s.Get(It.IsAny<CancellationToken>())).ReturnsAsync(new SchedulingSettings());
        var generalSettings = new Mock<ISettings<GeneralSettings>>();
        generalSettings.Setup(s => s.Get(It.IsAny<CancellationToken>())).ReturnsAsync(new GeneralSettings());
        dispatcher ??= HolidayDispatcher.With().Object;

        // Read after the sprint has ended unless the test says otherwise.
        var readAt = now ?? Instant.FromUtc(2026, 10, 15, 12, 0);
        var clock = Mock.Of<IDateTimeProvider>(p => p.Now == readAt);
        var idOrKey = new IdOrKey(sprintId.ToString());

        var summary = await new GetSprintScopeSummaryQueryHandler(accessor.Context, dispatcher, schedulingSettings.Object, generalSettings.Object, clock)
            .Handle(new GetSprintScopeSummaryQuery(idOrKey), ct);
        var scope = await new GetSprintScopeQueryHandler(accessor.Context, dispatcher, schedulingSettings.Object, generalSettings.Object, clock)
            .Handle(new GetSprintScopeQuery(idOrKey), ct);

        return (summary, scope);
    }

    private async Task<Guid> SeedTeam(CancellationToken ct)
    {
        var key = UniqueKeys.Next();
        var team = new WorkTeam(new SourceTeam(Guid.NewGuid(), key, "Atlas", new TeamCode($"T{key}"), TeamType.Team, true), SqlServerDbContextFixture.FixedNow);

        await using var accessor = new WaydDbContextAccessor(_fixture);
        accessor.Context.WorkTeams.Add(team);
        await accessor.Context.SaveChangesAsync(ct);

        return team.Id;
    }

    /// <summary>A sprint of the team's that it started at <paramref name="started"/> and has not completed.</summary>
    private async Task<Guid> SeedStartedSprint(Guid teamId, Instant started, CancellationToken ct)
    {
        var sprint = Iteration.Create("Team Sprint", IterationType.Sprint,
            new IterationDateRange(SprintStart, SprintEnd), teamId,
            OwnershipInfo.CreateWaydOwned(), [], EventActor.System, SqlServerDbContextFixture.FixedNow);

        await using var accessor = new WaydDbContextAccessor(_fixture);
        accessor.Context.Iterations.Add(sprint);
        await accessor.Context.SaveChangesAsync(ct);

        var timeline = new TeamSprintTimeline(teamId, [sprint], new TeamSprintSchedules([], new SprintSchedule(DateTimeZone.Utc, 1, SizingMethod.StoryPoints)));
        sprint.Start(timeline, started, EventActor.System, started).IsSuccess.Should().BeTrue();
        await accessor.Context.SaveChangesAsync(ct);

        return sprint.Id;
    }

    private sealed record SourceTeam(Guid Id, int Key, string Name, TeamCode Code, TeamType Type, bool IsActive) : ISimpleTeam;

    private async Task DeleteWorkItem(Guid workItemId, CancellationToken ct)
    {
        await using var context = _fixture.CreateContext();
        await context.Database.ExecuteSqlAsync($"DELETE FROM [Work].[WorkItems] WHERE [Id] = {workItemId};", ct);
    }
}
