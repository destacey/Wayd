using AwesomeAssertions;
using Moq;
using NodaTime;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.Requests.Organization;
using Wayd.Common.Domain.Enums.Organization;
using Wayd.Common.Domain.Kpis;
using Wayd.Common.Domain.StatusWorkflows.Enums;
using Wayd.Common.Models;
using Wayd.Tests.Shared;
using Wayd.Work.Application.Tests.Infrastructure;
using Wayd.Work.Application.WorkTeams.Kpis;
using Wayd.Work.Domain;
using Wayd.Work.Domain.Models;
using Wayd.Work.Domain.Tests.Data;
using Xunit;

namespace Wayd.Work.Application.Tests.Sut.WorkTeams.Kpis;

public sealed class TeamCycleTimeMetricTests : IDisposable
{
    private static readonly KpiPeriod September = new(new LocalDate(2026, 9, 1), new LocalDate(2026, 9, 30));

    private readonly FakeWorkDbContext _context = new();
    private readonly Mock<IDispatcher> _dispatcher = new();
    private readonly TestingDateTimeProvider _dateTimeProvider = new(new DateTime(2026, 11, 29, 12, 0, 0, DateTimeKind.Utc));
    private readonly TestingSystemCalendar _systemCalendar;
    private readonly Workspace _workspace = new WorkspaceFaker().AsExternal().WithKey(new WorkspaceKey("TEST")).Generate();
    private readonly WorkType _story = new WorkTypeFaker().AsStory().Generate();
    private readonly WorkType _feature = new WorkTypeFaker().AsFeature().Generate();
    private readonly WorkTeam _team;
    private int _nextNumber = 1;

    public TeamCycleTimeMetricTests()
    {
        _systemCalendar = new TestingSystemCalendar(_dateTimeProvider, "UTC");
        _team = new WorkTeamFaker(TeamType.Team).Generate();
        _context.AddWorkTeam(_team);
    }

    public void Dispose() => _context.Dispose();

    private TeamCycleTimeMetric Metric() => new(_context, _dispatcher.Object, _systemCalendar);

    private void InZone(string timeZone) =>
        _dispatcher
            .Setup(d => d.Send(It.Is<GetTeamTimeZoneHistoryQuery>(q => q.TeamId == _team.Id), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new TeamTimeZonePeriod(new LocalDate(2026, 1, 1), null, timeZone)]);

    /// <summary>An item done at <paramref name="done"/> after <paramref name="days"/> days in progress.</summary>
    private void AddItem(
        Instant done,
        double? days,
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
            .WithActivatedTimestamp(days is { } d ? done.Minus(Duration.FromHours(d * 24)) : null)
            .WithDoneTimestamp(done)
            .Generate();

        _context.AddWorkItem(item);
    }

    [Fact]
    public void Descriptor_ShouldBeTheRegisteredTeamCycleTime_OnOrganizationsTeamSubjectType()
    {
        // Act
        var descriptor = Metric().Descriptor;

        // Assert
        descriptor.Should().BeSameAs(WorkKpiMetrics.TeamCycleTime);
        descriptor.AppliesTo("organization.team").Should().BeTrue();
        descriptor.Supports(KpiMeasurementWindow.Cumulative(new LocalDate(2026, 2, 16))).Should().BeTrue();
        descriptor.Supports(KpiMeasurementWindow.PerPeriod).Should().BeFalse();
        descriptor.DefaultSampling.Should().Be(KpiSampling.AverageOfAll);
    }

    [Fact]
    public async Task Measure_ShouldTakeTheMedian_OfTheTeamsRequirementItemsDoneInTheWindow()
    {
        // Arrange
        AddItem(Instant.FromUtc(2026, 9, 2, 12, 0), 2);
        AddItem(Instant.FromUtc(2026, 9, 10, 12, 0), 4);
        AddItem(Instant.FromUtc(2026, 9, 20, 12, 0), 9);
        AddItem(Instant.FromUtc(2026, 9, 29, 12, 0), 5);
        AddItem(Instant.FromUtc(2026, 10, 1, 12, 0), 50);
        AddItem(Instant.FromUtc(2026, 9, 15, 12, 0), 50, StatusCategory.Removed);
        AddItem(Instant.FromUtc(2026, 9, 15, 12, 0), 50, type: _feature);
        AddItem(Instant.FromUtc(2026, 9, 15, 12, 0), 50, teamId: Guid.NewGuid());

        // Act
        var result = await Metric().Measure(_team.Id, September, KpiSampling.MedianOfAll, TestContext.Current.CancellationToken);

        // Assert — 2, 4, 5 and 9 days: the median is the mean of the middle two
        result.Value.Should().NotBeNull(result.NoValueReason);
        result.Value!.Value.Should().BeApproximately(4.5, 1e-9);
        result.Value.SampleSize.Should().Be(4);
    }

    [Fact]
    public async Task Measure_ShouldTakeTheAverage_WhenTheSamplingNamesIt()
    {
        // Arrange
        AddItem(Instant.FromUtc(2026, 9, 2, 12, 0), 2);
        AddItem(Instant.FromUtc(2026, 9, 10, 12, 0), 4);
        AddItem(Instant.FromUtc(2026, 9, 20, 12, 0), 9);
        var sampling = new KpiSampling(KpiSampleStatistic.Average, 100, KpiOutlierMethod.Balanced);

        // Act
        var result = await Metric().Measure(_team.Id, September, sampling, TestContext.Current.CancellationToken);

        // Assert
        result.Value!.Value.Should().BeApproximately(5, 1e-9);
        result.Value.SampleSize.Should().Be(3);
    }

    [Fact]
    public async Task Measure_ShouldLeaveOutTheOutliersTheSamplingTrims_AndCountOnlyTheItemsKept()
    {
        // Arrange — 1, 2, 3, 4 and 100 days
        foreach (var days in new[] { 1.0, 2, 3, 4, 100 })
            AddItem(Instant.FromUtc(2026, 9, 15, 12, 0), days);
        var forecasting = new KpiSampling(KpiSampleStatistic.Average, 80, KpiOutlierMethod.Forecasting);

        // Act
        var result = await Metric().Measure(_team.Id, September, forecasting, TestContext.Current.CancellationToken);

        // Assert — the slowest fifth left out: the average of 1 to 4
        result.Value!.Value.Should().BeApproximately(2.5, 1e-9);
        result.Value.SampleSize.Should().Be(4);
    }

    [Fact]
    public async Task Measure_ShouldLeaveOut_AnItemNeverActivated_OrDoneNoLaterThanActivated()
    {
        // Arrange
        AddItem(Instant.FromUtc(2026, 9, 2, 12, 0), 3);
        AddItem(Instant.FromUtc(2026, 9, 3, 12, 0), null);
        AddItem(Instant.FromUtc(2026, 9, 4, 12, 0), 0);

        // Act
        var result = await Metric().Measure(_team.Id, September, null, TestContext.Current.CancellationToken);

        // Assert
        result.Value!.Value.Should().BeApproximately(3, 1e-9);
        result.Value.SampleSize.Should().Be(1);
    }

    [Fact]
    public async Task Measure_ShouldCountTheWindowsDaysInTheTeamsTimeZone()
    {
        // Arrange — 03:00 UTC on 1 October is still 30 September in New York
        InZone("America/New_York");
        AddItem(Instant.FromUtc(2026, 10, 1, 3, 0), 6);
        AddItem(Instant.FromUtc(2026, 9, 1, 3, 0), 40);

        // Act
        var result = await Metric().Measure(_team.Id, September, null, TestContext.Current.CancellationToken);

        // Assert
        result.Value!.Value.Should().BeApproximately(6, 1e-9);
        result.Value.SampleSize.Should().Be(1);
    }

    [Fact]
    public async Task Measure_ShouldHaveNoValue_WhenNothingWasFinished()
    {
        // Arrange
        AddItem(Instant.FromUtc(2026, 10, 5, 12, 0), 3);

        // Act
        var result = await Metric().Measure(_team.Id, September, null, TestContext.Current.CancellationToken);

        // Assert
        result.Value.Should().BeNull();
        result.NoValueReason.Should().Be("No items were finished from 2026-09-01 to 2026-09-30.");
    }

    [Fact]
    public async Task Measure_ShouldSayWhy_WhenTheItemsFinishedNeverWentThroughActive()
    {
        // Arrange — no activation date, so no cycle time
        AddItem(Instant.FromUtc(2026, 9, 10, 12, 0), null);
        AddItem(Instant.FromUtc(2026, 9, 12, 12, 0), null);

        // Act
        var result = await Metric().Measure(_team.Id, September, null, TestContext.Current.CancellationToken);

        // Assert
        result.Value.Should().BeNull();
        result.NoValueReason.Should().Be("None of the 2 items finished from 2026-09-01 to 2026-09-30 went through Active, so none has a cycle time.");
    }

    [Fact]
    public async Task Measure_ShouldHaveNoValue_ForATeamOfTeams()
    {
        // Arrange
        var teamOfTeams = new WorkTeamFaker(TeamType.TeamOfTeams).Generate();
        _context.AddWorkTeam(teamOfTeams);
        AddItem(Instant.FromUtc(2026, 9, 2, 12, 0), 3, teamId: teamOfTeams.Id);

        // Act
        var result = await Metric().Measure(teamOfTeams.Id, September, null, TestContext.Current.CancellationToken);

        // Assert
        result.Value.Should().BeNull();
        result.NoValueReason.Should().Be("A team of teams has no cycle time of its own.");
    }

    [Fact]
    public async Task Measure_ShouldHaveNoValue_ForAnUnknownTeam()
    {
        // Act
        var result = await Metric().Measure(Guid.NewGuid(), September, null, TestContext.Current.CancellationToken);

        // Assert
        result.Value.Should().BeNull();
    }
}
