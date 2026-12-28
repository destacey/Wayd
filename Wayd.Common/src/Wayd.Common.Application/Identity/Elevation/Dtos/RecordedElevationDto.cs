using Wayd.Common.Domain.Authorization;

namespace Wayd.Common.Application.Identity.Elevation.Dtos;

/// <summary>One time a person had admin access on, from when they turned it on until it ended.</summary>
public sealed record RecordedElevationDto
{
    /// <summary>Tells one elevation from another.</summary>
    public required long Id { get; init; }

    /// <summary>Who had the access.</summary>
    public required ElevationPersonDto Person { get; init; }

    /// <summary>The areas it covered: those it started with, then those added later, in the order they were added.</summary>
    public required IReadOnlyList<RecordedElevationAreaDto> Areas { get; init; }

    /// <summary>Why the person needed the access, in their words.</summary>
    public required string Reason { get; init; }

    /// <summary>When it was turned on.</summary>
    public required Instant StartedAt { get; init; }

    /// <summary>When it ends, or ended. Earlier than the time asked for when it did not run out.</summary>
    public required Instant EndsAt { get; init; }

    /// <summary>How it ended. Null while it is on.</summary>
    public ElevationEnding? Ending { get; init; }

    /// <summary>
    /// Who ended it early: the person themselves, or whoever deactivated their account or changed the role behind
    /// it. Null when it did not end early, or when no person made that change.
    /// </summary>
    public ElevationPersonDto? EndedBy { get; init; }
}

/// <summary>An area an elevation covered.</summary>
/// <param name="Code">The area.</param>
/// <param name="Name">The area's display name.</param>
/// <param name="AddedAt">When it was added to an elevation already on. Null for an area it started with.</param>
public sealed record RecordedElevationAreaDto(ElevationArea Code, string Name, Instant? AddedAt);

/// <summary>A person named by an elevation.</summary>
/// <param name="Id">The user's id.</param>
/// <param name="Name">The user's display name. Empty when the account has none, null when the account no longer exists.</param>
public sealed record ElevationPersonDto(Guid Id, string? Name);

/// <summary>What the history of admin access can be narrowed to.</summary>
/// <param name="People">Everyone who has ever turned on admin access, by name.</param>
/// <param name="Areas">Every area.</param>
public sealed record ElevationHistoryFiltersDto(IReadOnlyList<ElevationPersonDto> People, IReadOnlyList<ElevationFilterAreaDto> Areas);

/// <summary>An area to narrow the history to.</summary>
/// <param name="Code">The area.</param>
/// <param name="Name">The area's display name.</param>
public sealed record ElevationFilterAreaDto(ElevationArea Code, string Name);
