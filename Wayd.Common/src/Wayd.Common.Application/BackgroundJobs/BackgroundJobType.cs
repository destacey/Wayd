using System.ComponentModel.DataAnnotations;

namespace Wayd.Common.Application.BackgroundJobs;

public enum BackgroundJobType
{
    // Integration Jobs

    [Display(Name = "People Full Sync", Description = "Run a full sync across all active people-sync connections (Entra, Workday). Re-fetches every worker and reconciles inactive employees.", Order = 1, GroupName = "Integration Jobs")]
    PeopleFullSync = 0,

    [Display(Name = "People Differential Sync", Description = "Run a differential sync across all active people-sync connections. Connectors that don't support incremental fetches transparently fall back to Full.", Order = 2, GroupName = "Integration Jobs")]
    PeopleDiffSync = 3,

    [Display(Name = "Work Full Sync", Description = "Run a full sync across all active work-management connections (Azure DevOps and any future Jira/GitHub connectors).", Order = 3, GroupName = "Integration Jobs")]
    WorkFullSync = 1,

    [Display(Name = "Work Differential Sync", Description = "Run a differential sync across all active work-management connections (only items changed since the last sync).", Order = 4, GroupName = "Integration Jobs")]
    WorkDiffSync = 2,


    // Data Replication Jobs

    [Display(Name = "Strategic Themes Sync", Description = "Synchronize the latest strategic themes data.", Order = 1003, GroupName = "Data Replication Jobs")]
    StrategicThemesSync = 1001,

    [Display(Name = "Projects Sync", Description = "Synchronize the latest projects data.", Order = 1002, GroupName = "Data Replication Jobs")]
    ProjectsSync = 1002,

    [Display(Name = "Iterations Sync", Description = "Synchronize the latest iterations data.", Order = 1001, GroupName = "Data Replication Jobs")]
    IterationsSync = 1003,

    [Display(Name = "Teams Sync", Description = "Synchronize the latest teams data.", Order = 1005, GroupName = "Data Replication Jobs")]
    TeamsSync = 1004,

    [Display(Name = "Estimation Scales Sync", Description = "Synchronize the latest estimation scales data.", Order = 1006, GroupName = "Data Replication Jobs")]
    EstimationScalesSync = 1005,

    [Display(Name = "External Systems Sync", Description = "Synchronize the latest outside systems data, which source links are built from.", Order = 1007, GroupName = "Data Replication Jobs")]
    ExternalSystemsSync = 1006,


    // Maintenance Jobs

    [Display(Name = "Portfolio Rank Rebalance", Description = "Re-space project ranks within each portfolio to clean, gap-free whole numbers, removing fractional drift accumulated from drag-to-rank operations.", Order = 2001, GroupName = "Maintenance Jobs")]
    PortfolioRankRebalance = 2000,

    [Display(Name = "Import Stall Recovery", Description = "Reclaim imports no worker will finish: re-queue runs whose message never arrived, and fail runs that stopped reporting progress so their remaining rows can be resumed.", Order = 2002, GroupName = "Maintenance Jobs")]
    ImportStallRecovery = 2001,

    [Display(Name = "Import Retention Sweep", Description = "Delete the stored copy of every imported row belonging to a run that finished more than 30 days ago. Run history and per-row outcomes are kept.", Order = 2003, GroupName = "Maintenance Jobs")]
    ImportRetentionSweep = 2002,

    [Display(Name = "Notification Retention Sweep", Description = "Delete notifications about changes more than 90 days old, read or not. The activity log keeps what happened.", Order = 2004, GroupName = "Maintenance Jobs")]
    NotificationRetentionSweep = 2003,

    [Display(Name = "Attachment Sweep", Description = "Delete images uploaded into a markdown field more than 24 hours ago that no saved record refers to, such as those pasted into a form that was then cancelled.", Order = 2005, GroupName = "Maintenance Jobs")]
    AttachmentSweep = 2004,

    [Display(Name = "Employee Access End", Description = "Deactivate every employee that a people sync does not manage whose access end date has passed, then bring the users linked to employees in step.", Order = 2006, GroupName = "Maintenance Jobs")]
    EmployeeAccessEnd = 2005,

    [Display(Name = "KPI Snapshots", Description = "Take each metric-sourced KPI's latest due value, and recalculate once and make final every computed value whose settle period has passed.", Order = 2007, GroupName = "Maintenance Jobs")]
    KpiSnapshots = 2006,
}
