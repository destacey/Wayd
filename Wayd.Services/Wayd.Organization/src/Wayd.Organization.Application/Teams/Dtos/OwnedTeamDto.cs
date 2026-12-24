using System.ComponentModel.DataAnnotations;

namespace Wayd.Organization.Application.Teams.Dtos;

/// <summary>The top of a team graph a business organization owns: a team or team of teams beneath no other today.</summary>
public sealed record OwnedTeamDto
{
    /// <summary>The team's id.</summary>
    [Required]
    public required Guid Id { get; init; }

    /// <summary>The team's numeric key, used in its URL.</summary>
    [Required]
    public required int Key { get; init; }

    /// <summary>The team's name.</summary>
    [Required]
    public required string Name { get; init; }

    /// <summary>The team's short code, unique across teams and teams of teams.</summary>
    [Required]
    public required string Code { get; init; }

    /// <summary>The team type's display name: "Team" or "Team of Teams".</summary>
    [Required]
    public required string Type { get; init; }

    /// <summary>
    /// Whether the owner is set on the team. False only under the top of the business organization tree, which owns every
    /// team with none set.
    /// </summary>
    [Required]
    public required bool IsOwnerSet { get; init; }
}
