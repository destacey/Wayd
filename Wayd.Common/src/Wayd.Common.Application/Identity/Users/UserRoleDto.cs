namespace Wayd.Common.Application.Identity.Users;

/// <summary>A role and whether it is assigned to a given user. Returned when listing a user's roles.</summary>
public sealed record UserRoleDto
{
    /// <summary>The role's id.</summary>
    public string? RoleId { get; set; }

    /// <summary>The role's name.</summary>
    public string? RoleName { get; set; }

    /// <summary>What the role is for; null when none is given.</summary>
    public string? Description { get; set; }

    /// <summary>Whether the role is assigned to the user.</summary>
    public bool Enabled { get; set; }
}