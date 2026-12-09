namespace Wayd.Common.Application.Identity.Roles;

/// <summary>A role with the permissions it grants. Returned by the get-role endpoints.</summary>
public sealed record RoleDto
{
    /// <summary>The role's id.</summary>
    public string Id { get; set; } = null!;

    /// <summary>The role's name, unique across roles.</summary>
    public string Name { get; set; } = null!;

    /// <summary>What the role is for; null when none is given.</summary>
    public string? Description { get; set; }

    /// <summary>
    /// Names of the permissions the role grants, such as Permissions.Projects.View. Null when the role was read without
    /// its permissions.
    /// </summary>
    public List<string>? Permissions { get; set; }
}