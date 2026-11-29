using System.ComponentModel.DataAnnotations;

namespace Wayd.Common.Domain.Kpis;

/// <summary>
/// Whether a computed measurement may still change on its own. Only measurements Wayd computed have a state.
/// </summary>
public enum KpiMeasurementState
{
    [Display(Name = "Provisional", Description = "Computed before the settle period passed; recalculated once when it does, to pick up data that synced in late.", Order = 1)]
    Provisional = 1,

    [Display(Name = "Final", Description = "Settled. Only a recalculation someone asks for and confirms replaces it.", Order = 2)]
    Final = 2
}
