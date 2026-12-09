using Wayd.Common.Application.Employees.Commands;

namespace Wayd.Web.Api.Models.Organizations.Employees;

/// <summary>Replaces an employee's details; every field is overwritten, so an omitted optional value is cleared.</summary>
public sealed record UpdateEmployeeRequest
{
    /// <summary>The id of the employee to update; must match the id in the route.</summary>
    public Guid Id { get; set; }

    /// <summary>The employee's first name. Required; at most 100 characters.</summary>
    public string FirstName { get; set; } = null!;

    /// <summary>The employee's middle name, if any; at most 100 characters.</summary>
    public string? MiddleName { get; set; }

    /// <summary>The employee's last name. Required; at most 100 characters.</summary>
    public string LastName { get; set; } = null!;

    /// <summary>A name suffix such as Jr. or III; at most 50 characters.</summary>
    public string? Suffix { get; set; }

    /// <summary>A personal title such as Dr. or Ms., not the job title; at most 50 characters.</summary>
    public string? Title { get; set; }

    /// <summary>The organization's identifier for the employee. Required; at most 64 characters.</summary>
    public string EmployeeNumber { get; set; } = null!;

    /// <summary>When the employee was hired, if known.</summary>
    public Instant? HireDate { get; set; }

    /// <summary>The employee's email address. Required; at most 256 characters.</summary>
    public string Email { get; set; } = null!;

    /// <summary>The employee's job title; at most 256 characters.</summary>
    public string? JobTitle { get; set; }

    /// <summary>The department the employee belongs to; at most 256 characters.</summary>
    public string? Department { get; set; }

    /// <summary>Where the employee works; at most 256 characters.</summary>
    public string? OfficeLocation { get; set; }

    /// <summary>The id of the employee's manager, or null for none.</summary>
    public Guid? ManagerId { get; set; }

    /// <summary>The working relationship, in the organization's own words, such as Advisor or Contractor.</summary>
    public string? EmployeeType { get; set; }

    /// <summary>
    /// The last day the employee keeps access, in <c>YYYY-MM-DD</c> form. Required. Once the day has passed the
    /// employee is deactivated, and any user linked to it with it.
    /// </summary>
    public LocalDate? AccessEndDate { get; set; }

    public UpdateEmployeeCommand ToUpdateEmployeeCommand()
    {
        PersonName personName = new(FirstName, MiddleName, LastName, Suffix, Title);
        EmailAddress emailAddress = (EmailAddress)Email;

        return new UpdateEmployeeCommand(Id, personName, EmployeeNumber, HireDate, emailAddress, JobTitle, Department, OfficeLocation, ManagerId, EmployeeType, AccessEndDate);
    }
}

public sealed class UpdateEmployeeRequestValidator : CustomValidator<UpdateEmployeeRequest>
{
    public UpdateEmployeeRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(p => p.FirstName)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(p => p.MiddleName)
            .MaximumLength(100);

        RuleFor(p => p.LastName)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(p => p.Suffix)
            .MaximumLength(50);

        RuleFor(p => p.Title)
            .MaximumLength(50);

        RuleFor(e => e.EmployeeNumber)
            .NotEmpty()
            .MaximumLength(64);

        RuleFor(e => e.Email)
            .NotEmpty()
            .MaximumLength(256);

        RuleFor(e => e.JobTitle)
            .MaximumLength(256);

        RuleFor(e => e.Department)
            .MaximumLength(256);

        RuleFor(e => e.OfficeLocation)
            .MaximumLength(256);

        RuleFor(e => e.EmployeeType)
            .MaximumLength(128);

        RuleFor(e => e.AccessEndDate)
            .NotNull();
    }
}
