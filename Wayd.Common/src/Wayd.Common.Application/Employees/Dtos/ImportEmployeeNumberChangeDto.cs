using Wayd.Common.Application.Validators;
using Wayd.Common.Models;

namespace Wayd.Common.Application.Employees.Dtos;

/// <summary>
/// One employee whose number an import changes. The employee is found by its current number, its email, or both;
/// given both, they must name the same employee.
/// </summary>
/// <param name="CurrentEmployeeNumber">The number the employee has now.</param>
/// <param name="Email">Any work address the employee is known by.</param>
/// <param name="NewEmployeeNumber">The number the employee is to have.</param>
public sealed record ImportEmployeeNumberChangeDto(
    string? CurrentEmployeeNumber,
    EmailAddress? Email,
    string NewEmployeeNumber);

public sealed class ImportEmployeeNumberChangeDtoValidator : CustomValidator<ImportEmployeeNumberChangeDto>
{
    public ImportEmployeeNumberChangeDtoValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(r => r)
            .Must(r => !string.IsNullOrWhiteSpace(r.CurrentEmployeeNumber) || r.Email is not null)
            .WithMessage("Either 'CurrentEmployeeNumber' or 'Email' is required to find the employee.")
            .WithName(nameof(ImportEmployeeNumberChangeDto.CurrentEmployeeNumber));

        RuleFor(r => r.CurrentEmployeeNumber)
            .MaximumLength(256);

        RuleFor(r => r.Email!)
            .SetValidator(new EmailAddressValidator())
            .When(r => r.Email is not null);

        // The longest number a people sync can hold as an employee's external id.
        RuleFor(r => r.NewEmployeeNumber)
            .NotEmpty()
            .MaximumLength(64);
    }
}
