using System.ComponentModel.DataAnnotations;

namespace Wayd.Common.Domain.Authorization;

/// <summary>How long an elevation lasts unless it is ended early. Each value is its number of hours.</summary>
public enum ElevationDuration
{
    [Display(Name = "1 hour", Order = 1)]
    OneHour = 1,

    [Display(Name = "4 hours", Order = 2)]
    FourHours = 4,

    [Display(Name = "8 hours", Order = 3)]
    EightHours = 8,
}
