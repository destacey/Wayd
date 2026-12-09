using System.ComponentModel.DataAnnotations;

namespace Wayd.StrategicManagement.Domain.Enums;

/// <summary>
/// The lifecycle status of a strategy. Stored by member name in a 32-character column, so keep every name within 32
/// characters.
/// </summary>
public enum StrategyStatus
{
    [Display(Name = "Draft", Description = "The strategy is in the planning phase.", Order = 1)]
    Draft = 1,

    [Display(Name = "Active", Description = "The strategy is currently being implemented.", Order = 2)]
    Active = 2,

    [Display(Name = "Completed", Description = "The strategy has been successfully executed.", Order = 3)]
    Completed = 3,

    [Display(Name = "Archived", Description = "The strategy is no longer active but retained for historical purposes.", Order = 4)]
    Archived = 4
}
