using Wayd.Common.Domain.Activities;

namespace Wayd.Common.Application.Identity.Elevation;

/// <summary>What the history of admin access is filtered and sorted by: one row for each elevation that has ended.</summary>
public sealed record ElevationHistoryRow
{
    /// <summary>The entry the elevation started with.</summary>
    public required ActivityLogEntry Started { get; init; }

    /// <summary>
    /// What to call the person: their name, or what stands in for one when the account has none or no longer exists.
    /// Never the username, usually an email address, which the reader may not be allowed to see.
    /// </summary>
    public required string PersonLabel { get; init; }

    /// <summary>Whether <see cref="PersonLabel"/> is the person's own name.</summary>
    public required bool IsNamed { get; init; }
}
