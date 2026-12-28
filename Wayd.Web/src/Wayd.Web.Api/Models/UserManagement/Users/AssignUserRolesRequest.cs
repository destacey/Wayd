namespace Wayd.Web.Api.Models.UserManagement.Users;

/// <summary>Replaces the roles a user holds. You cannot change your own roles, and the change is refused if it would leave no active user holding every permission the Admin role has.</summary>
public sealed record AssignUserRolesRequest
{
    /// <summary>The user's id; must match the id in the route.</summary>
    public string UserId { get; set; } = default!;

    /// <summary>Names of every role the user should hold; roles left out are removed.</summary>
    public List<string> RoleNames { get; set; } = [];

    public AssignUserRolesCommand ToAssignUserRolesRequest()
        => new(UserId, RoleNames);
}
