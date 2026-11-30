using System.ComponentModel.DataAnnotations;

namespace Wayd.Common.Domain.Kpis;

/// <summary>How a measurement's value was arrived at.</summary>
public enum KpiMeasurementSource
{
    [Display(Name = "Manual", Description = "The value was entered by hand.", Order = 1)]
    Manual = 1,

    [Display(Name = "System", Description = "Wayd computed the value from a metric.", Order = 2)]
    System = 2,

    [Display(Name = "Corrected", Description = "Wayd computed the value and a person changed it; the computed value is kept beside it, and recalculation never replaces it.", Order = 3)]
    Corrected = 3
}
