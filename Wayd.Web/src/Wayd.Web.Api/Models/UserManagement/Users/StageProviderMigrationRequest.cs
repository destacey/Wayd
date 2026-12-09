namespace Wayd.Web.Api.Models.UserManagement.Users;

/// <summary>Stages a move of a user's sign-in to another identity provider; the move completes on the user's next sign-in through that provider.</summary>
/// <param name="TargetProviderId">The <c>name</c> of the enabled identity provider the user will sign in through, which must differ from the current one; at most 50 characters.</param>
public sealed record StageProviderMigrationRequest(string TargetProviderId);

public sealed class StageProviderMigrationRequestValidator : CustomValidator<StageProviderMigrationRequest>
{
    public StageProviderMigrationRequestValidator()
    {
        RuleFor(r => r.TargetProviderId)
            .NotEmpty()
            .MaximumLength(50);
    }
}
