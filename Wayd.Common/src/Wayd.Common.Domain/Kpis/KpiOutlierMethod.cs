using System.ComponentModel.DataAnnotations;

namespace Wayd.Common.Domain.Kpis;

/// <summary>Which items a metric measured over a sample leaves out as outliers before its statistic is taken.</summary>
public enum KpiOutlierMethod
{
    [Display(Name = "Balanced", Description = "Trims equally from the fastest and the slowest items.", Order = 1)]
    Balanced = 1,

    [Display(Name = "Forecasting", Description = "Trims only the slowest items.", Order = 2)]
    Forecasting = 2
}
