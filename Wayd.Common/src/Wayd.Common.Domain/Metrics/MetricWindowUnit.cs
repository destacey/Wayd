using System.ComponentModel.DataAnnotations;

namespace Wayd.Common.Domain.Metrics;

/// <summary>What a metric's window on a record's page is counted in.</summary>
public enum MetricWindowUnit
{
    [Display(Name = "Days", Description = "A number of calendar days ending today, in the record's time zone.", Order = 1)]
    Days = 1,

    [Display(Name = "Periods", Description = "A number of the record's most recent completed periods: a Scrum team's sprints, or a Kanban team's cadence periods.", Order = 2)]
    Periods = 2
}
