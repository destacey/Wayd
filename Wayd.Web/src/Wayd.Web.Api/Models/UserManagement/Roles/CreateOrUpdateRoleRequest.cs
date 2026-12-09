namespace Wayd.Web.Api.Models.UserManagement.Roles;

/// <summary>Creates a role, or renames and redescribes an existing one when <c>id</c> is set. Built-in roles cannot be changed.</summary>
public sealed record CreateOrUpdateRoleRequest
{
    /// <summary>Id of the role to update; omit it to create a new role.</summary>
    public string? Id { get; set; }

    /// <summary>The role's name. Required; at most 256 characters.</summary>
    public string Name { get; set; } = default!;

    /// <summary>What the role is for.</summary>
    public string? Description { get; set; }

    public CreateOrUpdateRoleCommand ToCreateOrUpdateRoleCommand()
        => new(Id, Name, Description);
}

public sealed class CreateOrUpdateRoleRequestValidator : CustomValidator<CreateOrUpdateRoleRequest>
{
    public CreateOrUpdateRoleRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(r => r.Name)
            .NotEmpty()
            .MaximumLength(256);
    }
}
