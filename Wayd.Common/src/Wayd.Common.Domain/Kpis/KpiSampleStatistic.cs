using System.ComponentModel.DataAnnotations;

namespace Wayd.Common.Domain.Kpis;

/// <summary>How a metric measured over a sample of items reduces the items' values to one.</summary>
public enum KpiSampleStatistic
{
    [Display(Name = "Average", Description = "The mean of the items' values. A few slow items pull it up.", Order = 1)]
    Average = 1,

    [Display(Name = "Median", Description = "The middle item's value, or the mean of the middle two. A few slow items barely move it.", Order = 2)]
    Median = 2
}
