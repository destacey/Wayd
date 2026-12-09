namespace Wayd.Common.Application.Identity.Roles;

/// <summary>A role as listed in the roles list, without its permissions.</summary>
public sealed record RoleListDto
{
    /// <summary>The role's id.</summary>
    public string Id { get; set; } = null!;

    /// <summary>The role's name, unique across roles.</summary>
    public string Name { get; set; } = null!;

    /// <summary>What the role is for; null when none is given.</summary>
    public string? Description { get; set; }
}

