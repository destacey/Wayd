namespace Wayd.Web.Api.Models.UserManagement.Roles;

/// <summary>Replaces the set of permissions a role grants. The Admin role's permissions cannot be changed, and the change is refused if no active user would then hold every permission the Admin role has.</summary>
public sealed record UpdateRolePermissionsRequest
{
    /// <summary>The role's id; must match the id in the route.</summary>
    public string RoleId { get; set; } = default!;

    /// <summary>Every permission the role should grant, by name (such as <c>Permissions.Projects.Update</c>); permissions left out are removed, and an unknown name is refused. Required; may be empty.</summary>
    public List<string> Permissions { get; set; } = default!;

    public UpdateRolePermissionsCommand ToUpdateRolePermissionsCommand()
        => new(RoleId, Permissions);
}

public sealed class UpdateRolePermissionsRequestValidator : CustomValidator<UpdateRolePermissionsRequest>
{
    public UpdateRolePermissionsRequestValidator()
    {
        RuleFor(r => r.RoleId)
            .NotEmpty();
        RuleFor(r => r.Permissions)
            .NotNull();
    }
}
