namespace Wayd.Web.Api.Models.UserManagement.Users;

/// <summary>Adds users to a role and removes users from it in one request; at least one user must be added or removed.</summary>
public sealed record ManageRoleUsersRequest
{
    /// <summary>Id of the role whose holders change. Required.</summary>
    public string RoleId { get; set; } = default!;

    /// <summary>Ids of the users to give the role.</summary>
    public List<string> UserIdsToAdd { get; set; } = [];

    /// <summary>Ids of the users to take the role from.</summary>
    public List<string> UserIdsToRemove { get; set; } = [];

    public ManageRoleUsersCommand ToManageRoleUsersCommand()
        => new(RoleId, UserIdsToAdd, UserIdsToRemove);
}

public sealed class ManageRoleUsersRequestValidator : CustomValidator<ManageRoleUsersRequest>
{
    public ManageRoleUsersRequestValidator()
    {
        RuleFor(r => r.RoleId)
            .NotEmpty();
        RuleFor(r => r)
            .Must(r => (r.UserIdsToAdd != null && r.UserIdsToAdd.Count > 0) || (r.UserIdsToRemove != null && r.UserIdsToRemove.Count > 0))
            .WithMessage("At least one user must be added or removed.");
    }
}
