using System.ComponentModel.DataAnnotations;

namespace Wayd.Common.Domain.Kpis;

/// <summary>How often Wayd takes a measurement of a metric-sourced KPI.</summary>
public enum KpiSnapshotFrequency
{
    [Display(Name = "Weekly", Description = "One measurement a week, taken as of a chosen weekday.", Order = 1)]
    Weekly = 1,

    [Display(Name = "Monthly", Description = "One measurement a month, taken as of the month's last day.", Order = 2)]
    Monthly = 2
}
