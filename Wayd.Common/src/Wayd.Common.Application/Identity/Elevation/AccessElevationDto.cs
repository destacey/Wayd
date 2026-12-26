using Wayd.Common.Domain.Authorization;
using NodaTime;

namespace Wayd.Common.Application.Identity.Elevation;

/// <summary>What the current user can elevate, and what they have elevated now.</summary>
public sealed record AccessElevationDto
{
    /// <summary>The areas the user's roles let them elevate, elevated ones included. Empty for most users.</summary>
    public required IReadOnlyList<ElevationAreaDto> AvailableAreas { get; init; }

    /// <summary>The durations an elevation can be started for.</summary>
    public required IReadOnlyList<ElevationDurationDto> Durations { get; init; }

    /// <summary>The elevation in effect, or null when there is none.</summary>
    public ActiveElevationDto? Active { get; init; }
}

/// <summary>An area that can be elevated.</summary>
/// <param name="Code">The area.</param>
/// <param name="Name">The area's display name.</param>
/// <param name="Description">What elevating the area shows.</param>
/// <param name="Permission">The permission that takes effect while the area is elevated.</param>
public sealed record ElevationAreaDto(ElevationArea Code, string Name, string? Description, string Permission);

/// <summary>A length of time an elevation can last.</summary>
/// <param name="Code">The duration.</param>
/// <param name="Name">The duration's display name.</param>
public sealed record ElevationDurationDto(ElevationDuration Code, string Name);

/// <summary>An elevation in effect.</summary>
/// <param name="Areas">The areas elevated, in order.</param>
/// <param name="Reason">Why the user needed the access.</param>
/// <param name="StartedAt">When it was turned on.</param>
/// <param name="EndsAt">When it ends by itself.</param>
public sealed record ActiveElevationDto(IReadOnlyList<ElevationArea> Areas, string Reason, Instant StartedAt, Instant EndsAt);
