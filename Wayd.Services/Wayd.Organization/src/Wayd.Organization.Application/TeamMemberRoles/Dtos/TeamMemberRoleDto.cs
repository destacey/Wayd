using Mapster;

namespace Wayd.Organization.Application.TeamMemberRoles.Dtos;

/// <summary>A role a team member can hold on a team, such as Developer or Product Owner.</summary>
public sealed record TeamMemberRoleDto : IMapFrom<TeamMemberRole>
{
    /// <summary>The team member role's id.</summary>
    public Guid Id { get; set; }
    /// <summary>The team member role's numeric key, an alternate identifier.</summary>
    public int Key { get; set; }
    /// <summary>The role's display name.</summary>
    public required string Name { get; set; }
    /// <summary>What the role does, or null when none was given.</summary>
    public string? Description { get; set; }
    /// <summary>Whether the role can be given to team members and allocations. An inactive role stays on existing records.</summary>
    public bool IsActive { get; set; }

    /// <summary>Whether time allocated to a team in this role adds to the team's delivery capacity.</summary>
    public bool CountsTowardDeliveryCapacity { get; set; }
}
