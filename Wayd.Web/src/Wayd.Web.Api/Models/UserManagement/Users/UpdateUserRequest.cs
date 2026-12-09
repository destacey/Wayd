namespace Wayd.Web.Api.Models.UserManagement.Users;

/// <summary>Replaces a user's name, contact details and employee link; every field is overwritten.</summary>
public sealed record UpdateUserRequest
{
    /// <summary>The user's id; must match the id in the route.</summary>
    public string Id { get; set; } = null!;

    /// <summary>The user's first name. Required; at most 100 characters.</summary>
    public string FirstName { get; set; } = null!;

    /// <summary>The user's last name. Required; at most 100 characters.</summary>
    public string LastName { get; set; } = null!;

    /// <summary>The user's email address, unique across users. Required.</summary>
    public string Email { get; set; } = null!;

    /// <summary>The user's phone number, unique across users when given. Omitting it clears the number.</summary>
    public string? PhoneNumber { get; set; }

    /// <summary>Id of the employee record linked to the user; an employee can be linked to only one user. Null unlinks the user, who then loses what comes through the employee, such as project roles and team membership.</summary>
    public Guid? EmployeeId { get; set; }

    public UpdateUserCommand ToUpdateUserCommand()
        => new()
        {
            Id = Id,
            FirstName = FirstName,
            LastName = LastName,
            Email = Email,
            PhoneNumber = PhoneNumber,
            EmployeeId = EmployeeId,
            // The admin edit applies the employee link, so a null EmployeeId unlinks; the self-service
            // profile edit leaves it alone.
            ManageEmployeeLink = true
        };
}

/// <summary>
/// Validates a <see cref="UpdateUserRequest"/> by the rules of the <see cref="UpdateUserCommand"/> it maps to. The controller calls
/// <see cref="IUserService"/> directly rather than dispatching, so this is the only place those rules run.
/// </summary>
/// <remarks>The two share property names, so each failure is reported against the request's own property.</remarks>
public sealed class UpdateUserRequestValidator : CustomValidator<UpdateUserRequest>
{
    public UpdateUserRequestValidator(IValidator<UpdateUserCommand> commandValidator)
    {
        RuleFor(r => r).CustomAsync(async (request, context, cancellationToken) =>
        {
            var result = await commandValidator.ValidateAsync(request.ToUpdateUserCommand(), cancellationToken);
            foreach (var failure in result.Errors)
                context.AddFailure(failure);
        });
    }
}
