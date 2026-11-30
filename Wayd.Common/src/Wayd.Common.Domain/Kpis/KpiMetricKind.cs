using System.ComponentModel.DataAnnotations;

namespace Wayd.Common.Domain.Kpis;

/// <summary>
/// What sort of quantity a metric measures, which decides whether an empty sample is a value and how a parent may
/// combine its children's values.
/// </summary>
public enum KpiMetricKind
{
    [Display(Name = "Count", Description = "A number of things. Nothing to count is a real zero, and a parent sums its children.", Order = 1)]
    Count = 1,

    [Display(Name = "Duration", Description = "A length of time, such as a median in days. An empty sample has no value, and a parent recomputes it from the underlying data.", Order = 2)]
    Duration = 2,

    [Display(Name = "Ratio", Description = "One count over another. An empty denominator has no value, and a parent recomputes it from the summed parts.", Order = 3)]
    Ratio = 3
}
