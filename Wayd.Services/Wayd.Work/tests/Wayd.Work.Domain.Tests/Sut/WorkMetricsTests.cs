using Wayd.Common.Domain.Enums;
using Wayd.Common.Domain.Enums.Organization;
using Wayd.Common.Domain.Kpis;
using Wayd.Common.Domain.Metrics;
using Wayd.Common.Domain.Settings;
using Wayd.Work.Domain;

namespace Wayd.Work.Domain.Tests.Sut;

/// <summary>
/// Pins the metrics Work ships: the default set each methodology starts from, where each metric applies, how it is
/// read and counted, and that only cycle time is computed as a KPI, unchanged.
/// </summary>
public sealed class WorkMetricsTests
{
    public WorkMetricsTests()
    {
        WorkMetrics.Register();
        WorkKpiMetrics.Register();
    }

    [Fact]
    public void DefaultTeamSet_ForScrum_ShouldBeVelocityPredictabilitySayDoThenCycleTime()
    {
        // Act
        var set = MetricCatalogue.DefaultTeamSet(Methodology.Scrum, hasCadence: false);

        // Assert
        set.Should().Equal(WorkMetrics.TeamVelocity, WorkMetrics.TeamPredictability, WorkMetrics.TeamSayDo, WorkMetrics.TeamCycleTime);
    }

    [Fact]
    public void DefaultTeamSet_ForKanbanWithACadence_ShouldEndWithVelocity()
    {
        // Act
        var set = MetricCatalogue.DefaultTeamSet(Methodology.Kanban, hasCadence: true);

        // Assert
        set.Should().Equal(
            WorkMetrics.TeamWorkInProgress, WorkMetrics.TeamThroughput, WorkMetrics.TeamCycleTime, WorkMetrics.TeamOldestItemAge, WorkMetrics.TeamVelocity);
    }

    [Fact]
    public void DefaultTeamSet_ForKanbanWithoutACadence_ShouldLeaveOutVelocity()
    {
        // Act
        var set = MetricCatalogue.DefaultTeamSet(Methodology.Kanban, hasCadence: false);

        // Assert
        set.Should().Equal(WorkMetrics.TeamWorkInProgress, WorkMetrics.TeamThroughput, WorkMetrics.TeamCycleTime, WorkMetrics.TeamOldestItemAge);
    }

    [Fact]
    public void SprintMetrics_ShouldApplyToScrumTeamsOnly_ExceptVelocity_WhichAKanbanTeamHasWithACadence()
    {
        // Act
        var kanban = new[] { WorkMetrics.TeamPredictability, WorkMetrics.TeamSayDo }
            .Where(m => m.AppliesToTeam(Methodology.Kanban, hasCadence: true));

        // Assert
        kanban.Should().BeEmpty();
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
        // Assert
        WorkMetrics.TeamVelocity.Unit.Should().Be(MetricUnit.Sizing);
        WorkMetrics.TeamThroughput.Unit.Should().Be(MetricUnit.Sizing);
        WorkMetrics.TeamWorkInProgress.Unit.Should().Be(MetricUnit.Sizing);
        WorkMetrics.TeamCycleTime.Unit.Should().Be(MetricUnit.Fixed("days"));
        WorkMetrics.TeamOldestItemAge.Unit.Should().Be(MetricUnit.Fixed("days"));
        WorkMetrics.TeamPredictability.Unit.Should().Be(MetricUnit.None);
        WorkMetrics.TeamSayDo.Unit.Should().Be(MetricUnit.None);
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

    [Fact]
    public void KpiMetrics_ShouldBeCycleTimeAlone_WithTheMetricsCodeWindowsAndDirectionItHasAlwaysHad()
    {
        // Act
        var kpiMetrics = KpiMetrics.For(WorkMetrics.TeamSubjectType);

        // Assert
        kpiMetrics.Should().Equal(WorkKpiMetrics.TeamCycleTime);
        var cycleTime = WorkKpiMetrics.TeamCycleTime;
        cycleTime.Metric.Should().BeSameAs(WorkMetrics.TeamCycleTime);
        cycleTime.Code.Should().Be("work.team-cycle-time");
        cycleTime.Unit.Should().Be("days");
        cycleTime.Direction.Should().Be(KpiTargetDirection.Decrease);
        cycleTime.Kind.Should().Be(KpiMetricKind.Duration);
        cycleTime.SupportedWindows.Should().BeEquivalentTo([KpiWindowKind.Cumulative, KpiWindowKind.Rolling]);
        cycleTime.DefaultWindow.Should().Be(KpiMeasurementWindow.Rolling(90, KpiRollingUnit.Days));
        cycleTime.DefaultSampling.Should().Be(KpiSampling.AverageOfAll);
    }

    [Theory]
    [InlineData("work.team-velocity")]
    [InlineData("work.team-throughput")]
    [InlineData("work.team-work-in-progress")]
    [InlineData("work.team-predictability")]
    [InlineData("work.team-say-do")]
    [InlineData("work.team-oldest-item-age")]
    public void KpiMetrics_ShouldRefuseAMetricShownOnlyOnPages(string code)
    {
        // Act
        var result = KpiMetrics.Resolve(code);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(KpiErrors.MetricNotComputableAsKpi(MetricCatalogue.Resolve(code).Value.Name));
    }
}
