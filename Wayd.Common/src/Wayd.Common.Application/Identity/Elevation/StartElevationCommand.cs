using Wayd.Common.Domain.Authorization;
namespace Wayd.Common.Application.Identity.Elevation;

/// <summary>What a user asks for when elevating their access.</summary>
/// <param name="Areas">The areas to elevate; at least one.</param>
/// <param name="Reason">Why the access is needed. Recorded in the user's activity.</param>
/// <param name="Duration">How long the access lasts.</param>
public sealed record StartElevationCommand(IReadOnlyCollection<ElevationArea> Areas, string Reason, ElevationDuration Duration)
{
    /// <summary>The longest reason accepted.</summary>
    public const int MaxReasonLength = 512;
}
