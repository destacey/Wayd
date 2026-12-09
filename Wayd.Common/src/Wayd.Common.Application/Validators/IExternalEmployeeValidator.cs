namespace Wayd.Common.Application.Validators;

public sealed class IExternalEmployeeValidator : CustomValidator<IExternalEmployee>
{
    public IExternalEmployeeValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(e => e.Name)
            .NotNull()
            .SetValidator(new PersonNameValidator());

        RuleFor(e => e.EmployeeNumber)
            .NotEmpty()
            .MaximumLength(256);

        RuleFor(e => e.Email)
            .NotNull()
            .SetValidator(new EmailAddressValidator());

        RuleFor(e => e.JobTitle)
            .MaximumLength(256);

        RuleFor(e => e.Department)
            .MaximumLength(256);

        RuleFor(e => e.OfficeLocation)
            .MaximumLength(256);

        // Matches the Employee.EmployeeType column (128). The value is customer-configured free text from the
        // source (Workday's Worker_Type_Reference, Entra's employeeType); an over-long one would otherwise
        // fail SaveChanges with a truncation error and take the whole batch down with it.
        RuleFor(e => e.EmployeeType)
            .MaximumLength(128);
    }
}
