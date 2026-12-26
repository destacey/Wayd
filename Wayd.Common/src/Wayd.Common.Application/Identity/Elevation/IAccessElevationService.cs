using Wayd.Common.Domain.Authorization;
using CSharpFunctionalExtensions;

namespace Wayd.Common.Application.Identity.Elevation;

/// <summary>
/// Turns on, for a limited time, the permissions that show a user records hidden from everyone else. The user's
/// roles must already grant them; until elevated they have no effect.
/// </summary>
/// <remarks>
/// Elevation belongs to the user, so it applies to every browser they are signed in to, but never to a personal
/// access token or a connected application.
/// </remarks>
public interface IAccessElevationService
{
    /// <summary>The areas the user may elevate, and their elevation when one is active.</summary>
    Task<AccessElevationDto> GetElevation(string userId, CancellationToken cancellationToken);

    /// <summary>Elevates the areas. Fails while an elevation is active, or for an area the user's roles do not grant.</summary>
    Task<Result<AccessElevationDto>> StartElevation(string userId, StartElevationCommand command, CancellationToken cancellationToken);

    /// <summary>
    /// Adds areas to the active elevation without changing when it ends. Fails when none is active, or for an area
    /// the user's roles do not grant.
    /// </summary>
    Task<Result<AccessElevationDto>> AddElevationAreas(string userId, IReadOnlyCollection<ElevationArea> areas, CancellationToken cancellationToken);

    /// <summary>Ends the active elevation now. Does nothing when none is active.</summary>
    Task EndElevation(string userId, CancellationToken cancellationToken);
}
