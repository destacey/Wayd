namespace Wayd.Web.Api.Models.UserManagement.Profiles;

/// <summary>Changes the signed-in local user's password. Ends every session the user has, this one included, so the user signs in again with the new password.</summary>
/// <param name="CurrentPassword">The user's current password. Required.</param>
/// <param name="NewPassword">The new password: at least 8 characters with an uppercase letter, a lowercase letter and a digit, and different from the current one.</param>
public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword)
{
    public ChangePasswordCommand ToChangePasswordCommand()
        => new(CurrentPassword, NewPassword);
}
