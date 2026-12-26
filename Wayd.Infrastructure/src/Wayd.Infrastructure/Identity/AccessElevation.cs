using NodaTime;

namespace Wayd.Infrastructure.Identity;

/// <summary>
/// A user's latest elevation: the areas whose hidden records their admin permissions show them, and until when. It
/// is in effect only before <see cref="EndsAt"/>.
/// </summary>
/// <remarks>
/// One row per user, replaced by the next elevation, so two can never be active at once. The history is in the
/// user's activity.
/// </remarks>
public class AccessElevation
{
    public string UserId { get; set; } = null!;

    public List<ElevationArea> Areas { get; set; } = [];

    public string Reason { get; set; } = null!;

    public Instant StartedAt { get; set; }

    /// <summary>When it runs out, moved to the moment the user ended it if they did so early.</summary>
    public Instant EndsAt { get; set; }

    /// <summary>Changes on every write, so a writer that did not take the elevation lock cannot overwrite one that did.</summary>
    public byte[]? Version { get; set; }

    public bool IsActiveAt(Instant instant) => instant < EndsAt;
}
