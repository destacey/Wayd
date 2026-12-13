using Wayd.Common.Domain.Enums;
using Wayd.Common.Domain.Enums.Organization;
using Wayd.Common.Domain.Kpis;
using Wayd.Common.Domain.Metrics;
using Wayd.Common.Domain.Settings;
using Wayd.Work.Domain;

namespace Wayd.Work.Domain.Tests.Sut;

/// <summary>
/// Pins the metrics Work ships: the default set each methodology starts from, where each metric applies, and how it is
/// read and counted. The catalogue is process-wide, so a default set is read for Work's metrics alone.
/// </summary>
public sealed class WorkMetricsTests
{
    public WorkMetricsTests() => WorkMetrics.Register();

    [Fact]
    public void DefaultTeamSet_ForScrum_ShouldBeVelocityPredictabilitySayDoThenCycleTime()
    {
        // Act
        var set = MetricCatalogue.DefaultTeamSet(Methodology.Scrum, hasCadence: false).Where(m => WorkMetrics.All.Contains(m));

        // Assert
        set.Should().Equal(WorkMetrics.TeamVelocity, WorkMetrics.TeamPredictability, WorkMetrics.TeamSayDo, WorkMetrics.TeamCycleTime);
    }

    [Fact]
    public void DefaultTeamSet_ForKanbanWithACadence_ShouldEndWithVelocity()
    {
        // Act
        var set = MetricCatalogue.DefaultTeamSet(Methodology.Kanban, hasCadence: true).Where(m => WorkMetrics.All.Contains(m));

        // Assert
        set.Should().Equal(
            WorkMetrics.TeamWorkInProgress, WorkMetrics.TeamThroughput, WorkMetrics.TeamCycleTime, WorkMetrics.TeamOldestItemAge, WorkMetrics.TeamVelocity);
    }

    [Fact]
    public void DefaultTeamSet_ForKanbanWithoutACadence_ShouldLeaveOutVelocity()
    {
        // Act
        var set = MetricCatalogue.DefaultTeamSet(Methodology.Kanban, hasCadence: false).Where(m => WorkMetrics.All.Contains(m));

        // Assert
        set.Should().Equal(WorkMetrics.TeamWorkInProgress, WorkMetrics.TeamThroughput, WorkMetrics.TeamCycleTime, WorkMetrics.TeamOldestItemAge);
    }

    [Fact]
    public void SprintMetrics_ShouldApplyToScrumTeamsOnly_ExceptVelocity_WhichAKanbanTeamHasWithACadence()
    {
        // Arrange
        MetricDescriptor[] sprintOnly = [WorkMetrics.TeamPredictability, WorkMetrics.TeamSayDo];

        // Act
        var kanban = sprintOnly.Where(m => m.AppliesToTeam(Methodology.Kanban, hasCadence: true));
        var scrum = sprintOnly.Where(m => m.AppliesToTeam(Methodology.Scrum, hasCadence: false));

        // Assert
        kanban.Should().BeEmpty();
        scrum.Should().Equal(sprintOnly);
        WorkMetrics.TeamVelocity.AppliesToTeam(Methodology.Kanban, hasCadence: true).Should().BeTrue();
        WorkMetrics.TeamVelocity.AppliesToTeam(Methodology.Kanban, hasCadence: false).Should().BeFalse();
    }

    [Fact]
    public void FlowMetrics_ShouldApplyToEveryTeam_WhateverItsMethodologyAndCadence()
    {
        // Arrange
        MetricDescriptor[] flow = [WorkMetrics.TeamCycleTime, WorkMetrics.TeamThroughput, WorkMetrics.TeamWorkInProgress, WorkMetrics.TeamOldestItemAge];

        // Act
        var notEverywhere = flow.Where(m =>
            Enum.GetValues<Methodology>().Any(methodology => !m.AppliesToTeam(methodology, hasCadence: false)));

        // Assert
        notEverywhere.Should().BeEmpty();
    }

    [Fact]
    public void Units_ShouldFollowSizingForVelocityThroughputAndWorkInProgress_AndBeDaysForTheDurations()
    {
        // Act
        var units = WorkMetrics.All.ToDictionary(m => m.Code, m => m.Unit);

        // Assert
        units.Should().BeEquivalentTo(new Dictionary<string, MetricUnit>
        {
            [WorkMetrics.TeamVelocity.Code] = MetricUnit.Sizing,
            [WorkMetrics.TeamThroughput.Code] = MetricUnit.Sizing,
            [WorkMetrics.TeamWorkInProgress.Code] = MetricUnit.Sizing,
            [WorkMetrics.TeamCycleTime.Code] = MetricUnit.Fixed("days"),
            [WorkMetrics.TeamOldestItemAge.Code] = MetricUnit.Fixed("days"),
            [WorkMetrics.TeamPredictability.Code] = MetricUnit.None,
            [WorkMetrics.TeamSayDo.Code] = MetricUnit.None,
        });
    }

    [Fact]
    public void Windows_ShouldFollowTheSprintWindowForSprintMetrics_AndBeDaysForCycleTimeAndThroughput()
    {
        // Arrange
        var sprintMetrics = new SprintMetricsSettings { SprintWindow = 6 };

        // Act
        var defaults = WorkMetrics.All.ToDictionary(m => m.Code, m => m.Window?.Default(sprintMetrics));

        // Assert
        defaults.Should().BeEquivalentTo(new Dictionary<string, MetricWindow?>
        {
            [WorkMetrics.TeamVelocity.Code] = new(6, MetricWindowUnit.Periods),
            [WorkMetrics.TeamPredictability.Code] = new(6, MetricWindowUnit.Periods),
            [WorkMetrics.TeamSayDo.Code] = new(6, MetricWindowUnit.Periods),
            [WorkMetrics.TeamCycleTime.Code] = new(90, MetricWindowUnit.Days),
            [WorkMetrics.TeamThroughput.Code] = new(14, MetricWindowUnit.Days),
            [WorkMetrics.TeamWorkInProgress.Code] = null,
            [WorkMetrics.TeamOldestItemAge.Code] = null,
        });
    }

    [Fact]
    public void Sampling_ShouldBeTakenByCycleTimeAlone_DefaultingToTheAverageOfEveryItem()
    {
        // Act
        var sampled = WorkMetrics.All.Where(m => m.TakesSampling);

        // Assert
        sampled.Should().Equal(WorkMetrics.TeamCycleTime);
        WorkMetrics.TeamCycleTime.DefaultSampling.Should().Be(KpiSampling.AverageOfAll);
    }
}
