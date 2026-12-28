namespace Wayd.Common.Application.Identity.Elevation.Dtos;

/// <summary>How an elevation ended.</summary>
public enum ElevationEnding
{
    /// <summary>Its time was up.</summary>
    RanOut = 1,

    /// <summary>The person turned it off, or their account was deactivated or lost a role it rested on.</summary>
    EndedEarly = 2,

    /// <summary>The person started a new one before its time was up.</summary>
    Replaced = 3,
}
