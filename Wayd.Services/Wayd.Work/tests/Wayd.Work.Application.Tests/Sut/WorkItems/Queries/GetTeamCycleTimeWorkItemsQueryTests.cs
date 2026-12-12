using AwesomeAssertions;
using Moq;
using NodaTime;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.Requests.Organization;
using Wayd.Common.Domain.Enums.Organization;
using Wayd.Common.Domain.StatusWorkflows.Enums;
using Wayd.Common.Models;
using Wayd.Tests.Shared;
using Wayd.Work.Application.Tests.Infrastructure;
using Wayd.Work.Application.WorkItems.Queries;
using Wayd.Work.Domain.Models;
using Wayd.Work.Domain.Tests.Data;
using Xunit;

namespace Wayd.Work.Application.Tests.Sut.WorkItems.Queries;

public sealed class GetTeamCycleTimeWorkItemsQueryTests : IDisposable
{
    private static readonly LocalDate From = new(2026, 9, 1);
    private static readonly LocalDate To = new(2026, 9, 30);

    private readonly FakeWorkDbContext _context = new();
    private readonly Mock<IDispatcher> _dispatcher = new();
    private readonly TestingDateTimeProvider _dateTimeProvider = new(new DateTime(2026, 11, 29, 12, 0, 0, DateTimeKind.Utc));

    // UTC unless a test changes it, so a team with no operating model keeps the window's edges on UTC days.
    private readonly TestingSystemCalendar _systemCalendar;
    private readonly Workspace _workspace = new WorkspaceFaker().AsExternal().WithKey(new WorkspaceKey("TEST")).Generate();
    private readonly WorkType _story = new WorkTypeFaker().AsStory().Generate();
    private readonly WorkType _feature = new WorkTypeFaker().AsFeature().Generate();
    private readonly WorkTeam _team;
    private int _nextNumber = 1;

    public GetTeamCycleTimeWorkItemsQueryTests()
    {
        MapsterTestConfiguration.Ensure();
        _systemCalendar = new TestingSystemCalendar(_dateTimeProvider, "UTC");
        _team = new WorkTeamFaker(TeamType.Team).Generate();
        _context.AddWorkTeam(_team);
    }

    public void Dispose() => _context.Dispose();

    private GetTeamCycleTimeWorkItemsQueryHandler Handler() => new(_context, _dispatcher.Object, _dateTimeProvider, _systemCalendar);

    private void InZone(string timeZone) =>
        _dispatcher
            .Setup(d => d.Send(It.Is<GetTeamTimeZoneHistoryQuery>(q => q.TeamId == _team.Id), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new TeamTimeZonePeriod(new LocalDate(2026, 1, 1), null, timeZone)]);

    private WorkItem AddItem(
        Instant done,
        StatusCategory statusCategory = StatusCategory.Done,
        WorkType? type = null,
        Guid? teamId = null)
    {
        var item = new WorkItemFaker()
            .WithWorkspace(_workspace)
            .WithKey(new WorkItemKey(_workspace.Key, _nextNumber++))
            .WithType(type ?? _story)
            .WithTeamId(teamId ?? _team.Id)
            .WithStatusCategory(statusCategory)
            .WithDoneTimestamp(done)
            .Generate();

        _context.AddWorkItem(item);
        return item;
    }

    [Fact]
    public async Task Handle_UnknownTeam_ReturnsNull()
    {
        // Act
        var result = await Handler().Handle(new GetTeamCycleTimeWorkItemsQuery(Guid.NewGuid(), From, To), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeNull();
    }

    [Fact]
    public async Task Handle_ReturnsOnlyTheTeamsDoneRequirementItemsInsideTheRange()
    {
        // Arrange
        var first = AddItem(Instant.FromUtc(2026, 9, 1, 0, 0));
        var last = AddItem(Instant.FromUtc(2026, 9, 30, 23, 59));
        AddItem(Instant.FromUtc(2026, 10, 1, 0, 0));
        AddItem(Instant.FromUtc(2026, 8, 31, 23, 59));
        AddItem(Instant.FromUtc(2026, 9, 15, 0, 0), StatusCategory.Removed);
        AddItem(Instant.FromUtc(2026, 9, 15, 0, 0), type: _feature);
        AddItem(Instant.FromUtc(2026, 9, 15, 0, 0), teamId: Guid.NewGuid());

        // Act
        var result = await Handler().Handle(new GetTeamCycleTimeWorkItemsQuery(_team.Id, From, To), TestContext.Current.CancellationToken);

        // Assert
        var report = result.Value!;
        report.TimeZone.Should().Be("UTC");
        report.From.Should().Be(From);
        report.To.Should().Be(To);
        report.WorkItems.Select(w => w.Id).Should().BeEquivalentTo([first.Id, last.Id]);
    }

    [Fact]
    public async Task Handle_CountsTheRangeInTheTeamsTimeZone()
    {
        // Arrange
        InZone("America/New_York");
        var lateOnTheLastDay = AddItem(Instant.FromUtc(2026, 10, 1, 3, 0));
        AddItem(Instant.FromUtc(2026, 9, 1, 3, 0));

        // Act
        var result = await Handler().Handle(new GetTeamCycleTimeWorkItemsQuery(_team.Code.Value, From, To), TestContext.Current.CancellationToken);

        // Assert
        var report = result.Value!;
        report.TimeZone.Should().Be("America/New_York");
        report.WorkItems.Select(w => w.Id).Should().Equal(lateOnTheLastDay.Id);
    }

    [Fact]
    public async Task Handle_TeamWithNoOperatingModel_CountsInTheSystemTimeZone()
    {
        // Arrange — Chicago is on UTC−5:00 in September, so its September 30th ends at 05:00 UTC on October 1st
        _systemCalendar.TimeZone = "America/Chicago";
        var lateOnTheLastDay = AddItem(Instant.FromUtc(2026, 10, 1, 4, 0));
        AddItem(Instant.FromUtc(2026, 9, 1, 4, 0));

        // Act
        var result = await Handler().Handle(new GetTeamCycleTimeWorkItemsQuery(_team.Id, From, To), TestContext.Current.CancellationToken);

        // Assert
        var report = result.Value!;
        report.TimeZone.Should().Be("America/Chicago");
        report.WorkItems.Select(w => w.Id).Should().Equal(lateOnTheLastDay.Id);
    }

    [Fact]
    public async Task Handle_NoDates_UsesTheNinetyDaysThroughTodayInTheTeamsTimeZone()
    {
        // Arrange — noon UTC on the 29th is already the 30th in Auckland
        InZone("Pacific/Auckland");

        // Act
        var result = await Handler().Handle(new GetTeamCycleTimeWorkItemsQuery(_team.Id), TestContext.Current.CancellationToken);

        // Assert
        var report = result.Value!;
        report.To.Should().Be(new LocalDate(2026, 11, 30));
        report.From.Should().Be(new LocalDate(2026, 9, 1));
        report.TimeZone.Should().Be("Pacific/Auckland");
    }

    [Fact]
    public async Task Handle_EndingToday_Succeeds()
    {
        // Arrange
        var today = new LocalDate(2026, 11, 29);

        // Act
        var result = await Handler().Handle(new GetTeamCycleTimeWorkItemsQuery(_team.Id, From, today), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_EndingAfterTodayInTheTeamsTimeZone_Fails()
    {
        // Arrange — noon UTC on the 29th is already the 30th in Auckland
        InZone("Pacific/Auckland");
        var todayInAuckland = new LocalDate(2026, 11, 30);
        var tomorrowInAuckland = new LocalDate(2026, 12, 1);

        // Act
        var allowed = await Handler().Handle(new GetTeamCycleTimeWorkItemsQuery(_team.Id, From, todayInAuckland), TestContext.Current.CancellationToken);
        var refused = await Handler().Handle(new GetTeamCycleTimeWorkItemsQuery(_team.Id, From, tomorrowInAuckland), TestContext.Current.CancellationToken);

        // Assert
        allowed.IsSuccess.Should().BeTrue();
        refused.IsFailure.Should().BeTrue();
        refused.Error.Should().Be("The end date must not be in the future.");
    }
}
