using System.ComponentModel.DataAnnotations;

namespace Wayd.Common.Domain.Enums.AppIntegrations;

/// <summary>How much data a sync from an external system reads.</summary>
public enum SyncType
{
    /// <summary>Reads all data from the external system.</summary>
    [Display(Name = "Full", Description = "Full sync of all data.", Order = 1)]
    Full = 0,

    /// <summary>Reads only what changed in the external system since the last sync.</summary>
    [Display(Name = "Differential", Description = "Differential sync of data.", Order = 2)]
    Differential = 1
}
