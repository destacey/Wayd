namespace Wayd.Web.Api.Models.UserManagement.Users;

/// <summary>Converts a user who signs in through an OIDC provider to a local account that signs in with a password.</summary>
/// <param name="NewPassword">The password the user will sign in with: at least 8 characters with an uppercase letter, a lowercase letter and a digit.</param>
public sealed record ConvertToLocalAccountRequest(string NewPassword);

public sealed class ConvertToLocalAccountRequestValidator : CustomValidator<ConvertToLocalAccountRequest>
{
    public ConvertToLocalAccountRequestValidator()
    {
        RuleFor(r => r.NewPassword)
            .NotEmpty()
            .MinimumLength(8);
    }
}
