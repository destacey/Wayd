namespace Wayd.Web.Api.Models.UserManagement.Users;

/// <summary>Sets a new password for a local user, ending all of the user's sessions. Not available for users who sign in through an OIDC provider.</summary>
/// <param name="NewPassword">The new password: at least 8 characters with an uppercase letter, a lowercase letter and a digit.</param>
public sealed record ResetPasswordRequest(string NewPassword);
