using AwesomeAssertions;
using Moq;
using NodaTime;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.Metrics;
using Wayd.Common.Application.Requests.Organization;
using Wayd.Common.Domain.Enums.Organization;
using Wayd.Common.Domain.Kpis;
using Wayd.Common.Domain.Metrics;
using Wayd.Common.Domain.Models.Organizations;
using Wayd.Common.Domain.StatusWorkflows.Enums;
using Wayd.Common.Models;
using Wayd.Tests.Shared;
using Wayd.Work.Application.Iterations.Dtos;
using Wayd.Work.Application.Iterations.Queries;
using Wayd.Work.Application.Tests.Infrastructure;
using Wayd.Work.Application.WorkItems.Dtos;
using Wayd.Work.Application.WorkItems.Queries;
using Wayd.Work.Application.WorkTeams.Dtos;
using Wayd.Work.Application.WorkTeams.Metrics;
using Wayd.Work.Application.WorkTeams.Queries;
using Wayd.Work.Domain;
using Wayd.Work.Domain.Models;
using Wayd.Work.Domain.Tests.Data;
using Xunit;

namespace Wayd.Work.Application.Tests.Sut.WorkTeams.Metrics;

public sealed class TeamMetricCalculatorTests : IDisposable
{
    private static readonly Instant Now = Instant.FromUtc(2026, 12, 20, 12, 0);

    private readonly FakeWorkDbContext _context = new();
    private readonly Mock<IDispatcher> _dispatcher = new();
    private readonly TestingDateTimeProvider _dateTimeProvider = new(new DateTime(2026, 12, 20, 12, 0, 0, DateTimeKind.Utc));
    private readonly TestingSystemCalendar _systemCalendar;
    private readonly Workspace _workspace = new WorkspaceFaker().AsExternal().WithKey(new WorkspaceKey("TEST")).Generate();
    private readonly WorkType _story = new WorkTypeFaker().AsStory().Generate();
    private readonly WorkType _feature = new WorkTypeFaker().AsFeature().Generate();
    private readonly WorkTeam _team;
    private int _nextNumber = 1;

    public TeamMetricCalculatorTests()
    {
        _systemCalendar = new TestingSystemCalendar(_dateTimeProvider, "UTC");
        _team = new WorkTeamFaker(TeamType.Team).Generate();
        _context.AddWorkTeam(_team);

        _dispatcher
            .Setup(d => d.Send(It.Is<GetTeamTimeZoneHistoryQuery>(q => q.TeamId == _team.Id), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new TeamTimeZonePeriod(new LocalDate(2026, 1, 1), null, "UTC")]);
        _dispatcher
            .Setup(d => d.Send(It.IsAny<GetTeamsOldestInProgressWorkItemQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<Guid, InProgressWorkItemDto>());
        OperatesAs(Methodology.Scrum, SizingMethod.StoryPoints);
    }

    public void Dispose() => _context.Dispose();

    private TeamMetricCalculator Calculator() => new(_context, _dispatcher.Object, _systemCalendar, _dateTimeProvider);

    private async Task<IReadOnlyList<MetricValue>> Compute(params MetricComputation[] metrics) =>
        await Calculator().Compute(_team.Id, metrics, TestContext.Current.CancellationToken);

    private static MetricComputation Over(MetricDescriptor metric, int length, MetricWindowUnit unit, KpiSampling? sampling = null) =>
        new(metric, new MetricWindow(length, unit), sampling);

    private void OperatesAs(Methodology methodology, SizingMethod sizingMethod, ReportingCadence? cadence = null) =>
        History(new TeamSchedulePeriodDto(new LocalDate(2026, 1, 1), null, "UTC", 1, sizingMethod) { Methodology = methodology, Cadence = cadence });

    private void History(params TeamSchedulePeriodDto[] periods) =>
        _dispatcher
            .Setup(d => d.Send(It.Is<GetTeamScheduleHistoryQuery>(q => q.TeamId == _team.Id), It.IsAny<CancellationToken>()))
            .ReturnsAsync(periods);

    /// <summary>A sprint metrics report whose measured sprints are in the team's estimate averages as <paramref name="inEstimate"/> says, one per entry; by default one that is.</summary>
    private void SprintReport(int window, SprintMetricSummariesDto byEstimate, SizingMethod sizingMethod = SizingMethod.StoryPoints, SprintMetricSummariesDto? byCount = null, bool[]? inEstimate = null) =>
        _dispatcher
            .Setup(d => d.Send(It.Is<GetTeamSprintMetricsQuery>(q => q.TeamId == _team.Id && q.SprintWindow == window), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TeamSprintMetricsDto
            {
                TeamId = _team.Id,
                SprintWindow = window,
                SizingMethod = sizingMethod,
                ByCount = byCount ?? new SprintMetricSummariesDto(null, null, null),
                ByEstimate = byEstimate,
                Sprints = [.. (inEstimate ?? [true]).Select((inAverages, i) => new TeamSprintMetricsSprintDto
                {
                    Id = Guid.NewGuid(),
                    Key = i + 1,
                    Name = $"Sprint {i + 1}",
                    InEstimateAverages = inAverages,
                    ByCount = new SprintMetricFiguresDto(1, null, null),
                    ByEstimate = new SprintMetricFiguresDto(1, null, null),
                })],
                Excluded = [],
            });


    private void AddItem(StatusCategory status, Instant? activated, Instant? done, double? storyPoints = null, WorkType? type = null, Guid? teamId = null) =>
        _context.AddWorkItem(new WorkItemFaker()
            .WithWorkspace(_workspace)
            .WithKey(new WorkItemKey(_workspace.Key, _nextNumber++))
            .WithType(type ?? _story)
            .WithTeamId(teamId ?? _team.Id)
            .WithStatusCategory(status)
            .WithStoryPoints(storyPoints)
            .WithActivatedTimestamp(activated)
            .WithDoneTimestamp(done)
            .Generate());

    [Fact]
    public void Computes_ShouldTakeEveryWorkMetric_ForTeams()
    {
        // Act
        var calculator = Calculator();

        // Assert
        calculator.SubjectType.Should().Be("organization.team");
        WorkMetrics.All.Should().OnlyContain(m => calculator.Computes(m));
        calculator.Computes(new MetricDescriptor("test.team-metric-calculator.other", "Other", "Other.", KpiMetricKind.Count, MetricUnit.None, ["test.team-metric-calculator.other"])).Should().BeFalse();
    }

    [Fact]
    public async Task Compute_ShouldReadTheSprintMetricsReportOncePerWindow_ForTheThreeSprintMetrics()
    {
        // Arrange
        SprintReport(6, new SprintMetricSummariesDto(
            new SprintMetricSummaryDto(30, 20, 40, 5, 6),
            new SprintMetricSummaryDto(0.9, 0.8, 1, 0.1, 6),
            new SprintMetricSummaryDto(0.75, 0.5, 1, 0.2, 5)));

        // Act
        var values = await Compute(
            Over(WorkMetrics.TeamVelocity, 6, MetricWindowUnit.Periods),
            Over(WorkMetrics.TeamPredictability, 6, MetricWindowUnit.Periods),
            Over(WorkMetrics.TeamSayDo, 6, MetricWindowUnit.Periods));

        // Assert
        values.Should().Equal(
            MetricValue.Of(WorkMetrics.TeamVelocity.Code, 30, SizingMethod.StoryPoints, 6),
            MetricValue.Of(WorkMetrics.TeamPredictability.Code, 0.9, SizingMethod.StoryPoints, 6),
            MetricValue.Of(WorkMetrics.TeamSayDo.Code, 0.75, SizingMethod.StoryPoints, 5));
        _dispatcher.Verify(d => d.Send(It.IsAny<GetTeamSprintMetricsQuery>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Compute_ShouldGiveNoValue_WhenNoSprintInTheWindowCouldBeMeasured()
    {
        // Arrange
        SprintReport(4, new SprintMetricSummariesDto(null, null, null), inEstimate: []);

        // Act
        var values = await Compute(Over(WorkMetrics.TeamSayDo, 4, MetricWindowUnit.Periods));

        // Assert
        values.Should().ContainSingle().Which.Should().Be(
            MetricValue.NoValue(WorkMetrics.TeamSayDo.Code, "None of the team's last 4 completed sprints could be measured.", SizingMethod.StoryPoints));
    }

    [Fact]
    public async Task Compute_ShouldCountSprintsByItem_WhenNoneIsInTheTeamsSizingMethodYet()
    {
        // Arrange
        SprintReport(
            6,
            new SprintMetricSummariesDto(null, null, null),
            byCount: new SprintMetricSummariesDto(new SprintMetricSummaryDto(9, 7, 11, 1, 4), null, null),
            inEstimate: [false, false]);

        // Act
        var values = await Compute(Over(WorkMetrics.TeamVelocity, 6, MetricWindowUnit.Periods));

        // Assert
        values.Should().ContainSingle().Which.Should().Be(MetricValue.Of(WorkMetrics.TeamVelocity.Code, 9, SizingMethod.Count, 4));
    }

    [Fact]
    public async Task Compute_ShouldKeepEverySprintMetricInTheTeamsSizingMethod_WhenOneHasNoValueInIt()
    {
        // Arrange — points completed, but no commitment estimated; counted by item there would be one
        SprintReport(
            6,
            new SprintMetricSummariesDto(new SprintMetricSummaryDto(21, 13, 30, 5, 6), null, null),
            byCount: new SprintMetricSummariesDto(new SprintMetricSummaryDto(8, 6, 10, 1, 6), new SprintMetricSummaryDto(0.8, 0.6, 1, 0.1, 6), null),
            inEstimate: [true, true, true, true, true, true]);

        // Act
        var values = await Compute(
            Over(WorkMetrics.TeamVelocity, 6, MetricWindowUnit.Periods),
            Over(WorkMetrics.TeamPredictability, 6, MetricWindowUnit.Periods));

        // Assert
        values.Should().Equal(
            MetricValue.Of(WorkMetrics.TeamVelocity.Code, 21, SizingMethod.StoryPoints, 6),
            MetricValue.NoValue(WorkMetrics.TeamPredictability.Code, "None of the 6 sprints measured had a commitment in story points to compare with.", SizingMethod.StoryPoints));
    }

    [Fact]
    public async Task Compute_ShouldReadAKanbanTeamsVelocity_FromItsCadencePeriods()
    {
        // Arrange
        OperatesAs(Methodology.Kanban, SizingMethod.Count, ReportingCadence.Create(2, new LocalDate(2026, 1, 5)).Value);
        _dispatcher
            .Setup(d => d.Send(It.Is<GetTeamCadenceMetricsQuery>(q => q.TeamId == _team.Id && q.PeriodWindow == 5), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TeamCadenceMetricsDto
            {
                TeamId = _team.Id,
                PeriodWindow = 5,
                SizingMethod = SizingMethod.Count,
                ByEstimate = new CadenceVelocitySummaryDto(12, 8, 15, 2, 5),
                Periods = [],
            });

        // Act
        var values = await Compute(Over(WorkMetrics.TeamVelocity, 5, MetricWindowUnit.Periods));

        // Assert
        values.Should().ContainSingle().Which.Should().Be(MetricValue.Of(WorkMetrics.TeamVelocity.Code, 12, SizingMethod.Count, 5));
        _dispatcher.Verify(d => d.Send(It.IsAny<GetTeamSprintMetricsQuery>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Compute_ShouldReadVelocityFromSprints_ForAKanbanTeamWithNoCadence_ThatRanScrum()
    {
        // Arrange
        History(
            new TeamSchedulePeriodDto(new LocalDate(2026, 1, 1), new LocalDate(2026, 6, 30), "UTC", 1, SizingMethod.StoryPoints) { Methodology = Methodology.Scrum },
            new TeamSchedulePeriodDto(new LocalDate(2026, 7, 1), null, "UTC", 1, SizingMethod.StoryPoints) { Methodology = Methodology.Kanban });
        SprintReport(7, new SprintMetricSummariesDto(new SprintMetricSummaryDto(18, 10, 25, 4, 3), null, null));

        // Act
        var values = await Compute(Over(WorkMetrics.TeamVelocity, 7, MetricWindowUnit.Periods));

        // Assert
        values.Should().ContainSingle().Which.Value.Should().Be(18);
        _dispatcher.Verify(d => d.Send(It.IsAny<GetTeamCadenceMetricsQuery>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Compute_ShouldReadVelocityFromCadencePeriods_ForATeamThatNeverRanScrum_AndHasNoCadenceNow()
    {
        // Arrange — the cadence ended with the model it was on
        History(
            new TeamSchedulePeriodDto(new LocalDate(2026, 1, 1), new LocalDate(2026, 6, 30), "UTC", 1, SizingMethod.Count)
            {
                Methodology = Methodology.Kanban,
                Cadence = ReportingCadence.Create(2, new LocalDate(2026, 1, 5)).Value,
            },
            new TeamSchedulePeriodDto(new LocalDate(2026, 7, 1), null, "UTC", 1, SizingMethod.Count) { Methodology = Methodology.Kanban });
        _dispatcher
            .Setup(d => d.Send(It.Is<GetTeamCadenceMetricsQuery>(q => q.TeamId == _team.Id && q.PeriodWindow == 5), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TeamCadenceMetricsDto
            {
                TeamId = _team.Id,
                PeriodWindow = 5,
                SizingMethod = SizingMethod.Count,
                ByEstimate = new CadenceVelocitySummaryDto(7, 5, 9, 1, 5),
                Periods = [],
            });

        // Act
        var values = await Compute(Over(WorkMetrics.TeamVelocity, 5, MetricWindowUnit.Periods));

        // Assert
        values.Should().ContainSingle().Which.Should().Be(MetricValue.Of(WorkMetrics.TeamVelocity.Code, 7, SizingMethod.Count, 5));
        _dispatcher.Verify(d => d.Send(It.IsAny<GetTeamSprintMetricsQuery>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Compute_ShouldMeasureCycleTime_OverTheDaysEndingToday_WithTheChosenSampling()
    {
        // Arrange — 2, 4 and 9 days, done inside the last 30 days; one done 31 days ago is outside
        AddItem(StatusCategory.Done, Now.Minus(Duration.FromDays(4)), Now.Minus(Duration.FromDays(2)));
        AddItem(StatusCategory.Done, Now.Minus(Duration.FromDays(14)), Now.Minus(Duration.FromDays(10)));
        AddItem(StatusCategory.Done, Now.Minus(Duration.FromDays(38)), Now.Minus(Duration.FromDays(29)));
        AddItem(StatusCategory.Done, Now.Minus(Duration.FromDays(80)), Now.Minus(Duration.FromDays(31)));

        // Act
        var values = await Compute(Over(WorkMetrics.TeamCycleTime, 30, MetricWindowUnit.Days, KpiSampling.MedianOfAll));

        // Assert
        var value = values.Should().ContainSingle().Subject;
        value.Value.Should().BeApproximately(4, 1e-9);
        value.SampleSize.Should().Be(3);
        value.SizingMethod.Should().BeNull();
    }

    [Fact]
    public async Task Compute_ShouldGiveNoValue_ForCycleTime_WhenNothingWasFinishedInTheWindow()
    {
        // Act
        var values = await Compute(Over(WorkMetrics.TeamCycleTime, 14, MetricWindowUnit.Days, KpiSampling.AverageOfAll));

        // Assert
        values.Should().ContainSingle().Which.Should().Be(
            MetricValue.NoValue(WorkMetrics.TeamCycleTime.Code, "No items were finished from 2026-12-07 to 2026-12-20."));
    }

    [Fact]
    public async Task Compute_ShouldSayWhy_ForCycleTime_WhenTheItemsFinishedHaveNoCycleTime()
    {
        // Arrange — done without ever being activated
        AddItem(StatusCategory.Done, null, Now.Minus(Duration.FromDays(2)));

        // Act
        var values = await Compute(Over(WorkMetrics.TeamCycleTime, 14, MetricWindowUnit.Days, KpiSampling.AverageOfAll));

        // Assert
        values.Should().ContainSingle().Which.NoValueReason.Should().Be(
            "The one item finished from 2026-12-07 to 2026-12-20 never went through Active, so it has no cycle time.");
    }

    [Fact]
    public async Task Compute_ShouldSumThroughput_InTheTeamsSizingMethod_OverItsRequirementItemsDoneInTheWindow()
    {
        // Arrange
        AddItem(StatusCategory.Done, null, Now.Minus(Duration.FromDays(1)), storyPoints: 3);
        AddItem(StatusCategory.Done, null, Now.Minus(Duration.FromDays(13)), storyPoints: 5);
        AddItem(StatusCategory.Done, null, Now.Minus(Duration.FromDays(5)));
        AddItem(StatusCategory.Done, null, Now.Minus(Duration.FromDays(20)), storyPoints: 8);
        AddItem(StatusCategory.Removed, null, Now.Minus(Duration.FromDays(2)), storyPoints: 8);
        AddItem(StatusCategory.Done, null, Now.Minus(Duration.FromDays(2)), storyPoints: 8, type: _feature);
        AddItem(StatusCategory.Done, null, Now.Minus(Duration.FromDays(2)), storyPoints: 8, teamId: Guid.NewGuid());

        // Act
        var values = await Compute(Over(WorkMetrics.TeamThroughput, 14, MetricWindowUnit.Days));

        // Assert — 3 + 5 over the two estimated items; the unestimated one adds nothing to either
        values.Should().ContainSingle().Which.Should().Be(MetricValue.Of(WorkMetrics.TeamThroughput.Code, 8, SizingMethod.StoryPoints, 2));
    }

    [Fact]
    public async Task Compute_ShouldCountWorkInProgress_ByItems_WhenTheTeamSizesByCount()
    {
        // Arrange
        OperatesAs(Methodology.Scrum, SizingMethod.Count);
        AddItem(StatusCategory.Active, Now.Minus(Duration.FromDays(3)), null, storyPoints: 5);
        AddItem(StatusCategory.Active, Now.Minus(Duration.FromDays(1)), null);
        AddItem(StatusCategory.Proposed, null, null, storyPoints: 5);
        AddItem(StatusCategory.Active, Now.Minus(Duration.FromDays(1)), null, type: _feature);

        // Act
        var values = await Compute(new MetricComputation(WorkMetrics.TeamWorkInProgress, null, null));

        // Assert
        values.Should().ContainSingle().Which.Should().Be(MetricValue.Of(WorkMetrics.TeamWorkInProgress.Code, 2, SizingMethod.Count, 2));
    }

    [Fact]
    public async Task Compute_ShouldGiveTheOldestItemsAge_InDays()
    {
        // Arrange
        _dispatcher
            .Setup(d => d.Send(It.Is<GetTeamsOldestInProgressWorkItemQuery>(q => q.TeamIds.Contains(_team.Id)), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<Guid, InProgressWorkItemDto>
            {
                [_team.Id] = new() { Id = Guid.NewGuid(), Key = "TEST-1", WorkspaceKey = "TEST", Title = "Oldest", ActivatedOn = Now.Minus(Duration.FromHours(36)) },
            });

        // Act
        var values = await Compute(new MetricComputation(WorkMetrics.TeamOldestItemAge, null, null));

        // Assert
        values.Should().ContainSingle().Which.Should().Be(MetricValue.Of(WorkMetrics.TeamOldestItemAge.Code, 1.5));
    }

    [Fact]
    public async Task Compute_ShouldGiveNoValue_ForTheOldestItemsAge_WhenNothingIsInProgress()
    {
        // Act
        var values = await Compute(new MetricComputation(WorkMetrics.TeamOldestItemAge, null, null));

        // Assert
        values.Should().ContainSingle().Which.Should().Be(MetricValue.NoValue(WorkMetrics.TeamOldestItemAge.Code, "Nothing is in progress."));
    }

    [Fact]
    public async Task Compute_ShouldSayWhy_ForTheOldestItemsAge_WhenNothingInProgressHasAnActivationDate()
    {
        // Arrange
        AddItem(StatusCategory.Active, null, null);
        AddItem(StatusCategory.Active, null, null);

        // Act
        var values = await Compute(new MetricComputation(WorkMetrics.TeamOldestItemAge, null, null));

        // Assert
        values.Should().ContainSingle().Which.Should().Be(
            MetricValue.NoValue(WorkMetrics.TeamOldestItemAge.Code, "None of the 2 items in progress has an activation date."));
    }
}
