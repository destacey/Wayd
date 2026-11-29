using System.Linq.Expressions;
using FluentAssertions;
using Hangfire;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Wayd.Common.Application.BackgroundJobs;
using Wayd.Web.Api.Interfaces;
using Wayd.Web.Api.Services;

namespace Wayd.Web.Api.Tests.Sut.Services;

public sealed class DefaultRecurringJobsTests
{
    private readonly Mock<IJobService> _jobService = new();
    private readonly List<(string JobId, string Cron)> _added = [];

    public DefaultRecurringJobsTests()
    {
        _jobService
            .Setup(s => s.AddOrUpdate(It.IsAny<string>(), It.IsAny<Expression<Func<Task>>>(), It.IsAny<Func<string>>()))
            .Callback((string jobId, Expression<Func<Task>> _, Func<string> cron) => _added.Add((jobId, cron())));
        _jobService
            .Setup(s => s.RemoveRecurringJobsInvoking(It.IsAny<string>()))
            .Returns([]);
    }

    private IServiceProvider CreateServices()
    {
        var services = new ServiceCollection();
        services.AddSingleton(new Mock<JobStorage>().Object);
        services.AddSingleton(_jobService.Object);
        services.AddSingleton(new Mock<IJobManager>().Object);
        services.AddLogging();
        return services.BuildServiceProvider();
    }

    private void ScheduledJobsAre(params RecurringJobDto[] jobs) =>
        _jobService.Setup(s => s.GetRecurringJobs()).Returns(jobs);

    [Fact]
    public void EnsureDefaultRecurringJobs_RemovesSchedulesForTheRetiredTeamGraphSync()
    {
        // Arrange — the method left IJobManager with the graph tables; a schedule for it fails every trigger
        ScheduledJobsAre();
        _jobService
            .Setup(s => s.RemoveRecurringJobsInvoking("RunSyncTeamsWithGraphTables"))
            .Returns(["team-graph-sync"]);

        // Act
        CreateServices().EnsureDefaultRecurringJobs();

        // Assert
        _jobService.Verify(s => s.RemoveRecurringJobsInvoking("RunSyncTeamsWithGraphTables"), Times.Once);
    }

    [Fact]
    public void EnsureDefaultRecurringJobs_SchedulesEverySweepWhenNothingRunsThem()
    {
        // Arrange
        ScheduledJobsAre(new RecurringJobDto { Id = "people-sync", Action = nameof(IJobManager.RunPeopleSync) });

        // Act
        CreateServices().EnsureDefaultRecurringJobs();

        // Assert
        _added.Select(a => a.JobId).Should().BeEquivalentTo(
            DefaultRecurringJobs.ImportStallRecoveryJobId,
            DefaultRecurringJobs.ImportRetentionSweepJobId,
            DefaultRecurringJobs.NotificationRetentionSweepJobId,
            DefaultRecurringJobs.AttachmentSweepJobId,
            DefaultRecurringJobs.EmployeeAccessEndJobId,
            DefaultRecurringJobs.KpiSnapshotsJobId);
    }

    [Fact]
    public void EnsureDefaultRecurringJobs_RunsTheKpiSnapshotsHourly()
    {
        // Arrange
        ScheduledJobsAre();

        // Act
        CreateServices().EnsureDefaultRecurringJobs();

        // Assert — a snapshot day ends at midnight in the system zone, which no UTC daily schedule can name
        _added.Single(a => a.JobId == DefaultRecurringJobs.KpiSnapshotsJobId).Cron.Should().Be("20 * * * *");
    }

    [Fact]
    public void EnsureDefaultRecurringJobs_RunsTheRetentionSweepOnceADay()
    {
        // Arrange
        ScheduledJobsAre();

        // Act
        CreateServices().EnsureDefaultRecurringJobs();

        // Assert — a 30-day window does not need checking more often than that
        _added.Single(a => a.JobId == DefaultRecurringJobs.ImportRetentionSweepJobId).Cron.Should().Be("0 3 * * *");
    }

    [Fact]
    public void EnsureDefaultRecurringJobs_RunsTheNotificationSweepOnceADayAfterTheImportSweep()
    {
        // Arrange
        ScheduledJobsAre();

        // Act
        CreateServices().EnsureDefaultRecurringJobs();

        // Assert
        _added.Single(a => a.JobId == DefaultRecurringJobs.NotificationRetentionSweepJobId).Cron.Should().Be("30 3 * * *");
    }

    [Fact]
    public void EnsureDefaultRecurringJobs_RunsTheEmployeeAccessEndHourly()
    {
        // Arrange
        ScheduledJobsAre();

        // Act
        CreateServices().EnsureDefaultRecurringJobs();

        // Assert — access ends at midnight in the system zone, which no UTC daily schedule can name
        _added.Single(a => a.JobId == DefaultRecurringJobs.EmployeeAccessEndJobId).Cron.Should().Be("45 * * * *");
    }

    [Fact]
    public void EnsureDefaultRecurringJobs_RunsTheAttachmentSweepHourly()
    {
        // Arrange
        ScheduledJobsAre();

        // Act
        CreateServices().EnsureDefaultRecurringJobs();

        // Assert — an abandoned upload is kept 24 hours, so hourly removes it soon after
        _added.Single(a => a.JobId == DefaultRecurringJobs.AttachmentSweepJobId).Cron.Should().Be("15 * * * *");
    }

    [Fact]
    public void EnsureDefaultRecurringJobs_LeavesAScheduleAnAdminAlreadyMadeAlone()
    {
        // Arrange — every sweep, scheduled under names of the admin's own
        ScheduledJobsAre(
            new RecurringJobDto { Id = "nightly-import-recovery", Action = nameof(IJobManager.RunImportStallRecovery) },
            new RecurringJobDto { Id = "weekly-import-purge", Action = nameof(IJobManager.RunImportRetentionSweep) },
            new RecurringJobDto { Id = "weekly-notification-purge", Action = nameof(IJobManager.RunNotificationRetentionSweep) },
            new RecurringJobDto { Id = "my-attachment-sweep", Action = nameof(IJobManager.RunAttachmentSweep) },
            new RecurringJobDto { Id = "nightly-access-end", Action = nameof(IJobManager.RunEmployeeAccessEnd) },
            new RecurringJobDto { Id = "daily-kpi-snapshots", Action = nameof(IJobManager.RunKpiSnapshots) });

        // Act
        CreateServices().EnsureDefaultRecurringJobs();

        // Assert — not replaced, and not joined by a second
        _added.Should().BeEmpty();
    }

    [Fact]
    public void EnsureDefaultRecurringJobs_AddsOnlyTheSweepThatIsMissing()
    {
        // Arrange — a deployment from before the retention sweeps had defaults
        ScheduledJobsAre(new RecurringJobDto { Id = DefaultRecurringJobs.ImportStallRecoveryJobId, Action = nameof(IJobManager.RunImportStallRecovery) });

        // Act
        CreateServices().EnsureDefaultRecurringJobs();

        // Assert
        _added.Select(a => a.JobId).Should().Equal(
            DefaultRecurringJobs.ImportRetentionSweepJobId,
            DefaultRecurringJobs.NotificationRetentionSweepJobId,
            DefaultRecurringJobs.AttachmentSweepJobId,
            DefaultRecurringJobs.EmployeeAccessEndJobId,
            DefaultRecurringJobs.KpiSnapshotsJobId);
    }
}
