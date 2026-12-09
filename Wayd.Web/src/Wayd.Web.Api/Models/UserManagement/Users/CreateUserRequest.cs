namespace Wayd.Web.Api.Models.UserManagement.Users;

/// <summary>Creates a user account that signs in either with a local password or through Microsoft Entra ID.</summary>
public sealed record CreateUserRequest
{
    /// <summary>The user's first name. Required; at most 100 characters.</summary>
    public required string FirstName { get; set; }

    /// <summary>The user's last name. Required; at most 100 characters.</summary>
    public required string LastName { get; set; }

    /// <summary>The user's email address, unique across users. Required.</summary>
    public required string Email { get; set; }

    /// <summary>The user's phone number, unique across users when given.</summary>
    public string? PhoneNumber { get; set; }

    /// <summary>Id of the employee record to link the user to; an employee can be linked to only one user. Omit to leave the user unlinked.</summary>
    public Guid? EmployeeId { get; set; }

    /// <summary>How the user signs in: <c>Wayd</c> for a local account with a password, or <c>MicrosoftEntraId</c>. Required.</summary>
    public required string LoginProvider { get; set; }

    /// <summary>
    /// Microsoft Entra ID users only: the tenant their first sign-in is linked from.
    /// Optional when the Entra provider allows a single tenant.
    /// </summary>
    public string? TenantId { get; set; }

    /// <summary>The initial password for a <c>Wayd</c> account, which the user must change at first sign-in: at least 8 characters with an uppercase letter, a lowercase letter and a digit. Required for <c>Wayd</c> accounts and must be omitted for any other provider.</summary>
    public string? Password { get; set; }

    /// <summary>Names of the roles to give the user; at least one, and each must exist.</summary>
    public List<string> RoleNames { get; set; } = [];

    public CreateUserCommand ToCreateUserCommand()
        => new()
        {
            FirstName = FirstName,
            LastName = LastName,
            Email = Email,
            PhoneNumber = PhoneNumber,
            EmployeeId = EmployeeId,
            LoginProvider = LoginProvider,
            TenantId = TenantId,
            Password = Password,
            RoleNames = RoleNames
        };
}

/// <summary>
/// Validates a <see cref="CreateUserRequest"/> by the rules of the <see cref="CreateUserCommand"/> it maps to. The controller calls
/// <see cref="IUserService"/> directly rather than dispatching, so this is the only place those rules run.
/// </summary>
/// <remarks>The two share property names, so each failure is reported against the request's own property.</remarks>
public sealed class CreateUserRequestValidator : CustomValidator<CreateUserRequest>
{
    public CreateUserRequestValidator(IValidator<CreateUserCommand> commandValidator)
    {
        RuleFor(r => r).CustomAsync(async (request, context, cancellationToken) =>
        {
            var result = await commandValidator.ValidateAsync(request.ToCreateUserCommand(), cancellationToken);
            foreach (var failure in result.Errors)
                context.AddFailure(failure);
        });
    }
}
