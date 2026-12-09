using CsvHelper;
using Wayd.Common.Application.Employees.Dtos;
using Wayd.Common.Extensions;

namespace Wayd.Web.Api.Models.Organizations.Employees;

/// <summary>
/// A single CSV row for the employee import. References the row's manager by employee number so an entire
/// management tree can be imported at once; linkage is resolved server-side after all rows are created.
/// </summary>
[CsvRecord]
public sealed partial class ImportEmployeeRequest
{
    /// <summary>
    /// The caller's own key for this row, unique within the file (case-insensitively). Results are
    /// reported against it, and it is how a row is identified without depending on a display name.
    /// Leave a cell blank and the row is known by its position instead, but the column itself must be
    /// in the file.
    /// </summary>
    public string? ImportId { get; set; }

    /// <summary>The employee's natural key, unique across the company.</summary>
    public string EmployeeNumber { get; set; } = default!;

    /// <summary>The employee's first name. Required; at most 100 characters.</summary>
    public string FirstName { get; set; } = default!;

    /// <summary>The employee's middle name, if any; at most 100 characters.</summary>
    public string? MiddleName { get; set; }

    /// <summary>The employee's last name. Required; at most 100 characters.</summary>
    public string LastName { get; set; } = default!;

    /// <summary>The employee's primary email address. Required; a valid address of at most 256 characters.</summary>
    public string Email { get; set; } = default!;

    /// <summary>The date the employee was hired.</summary>
    public DateTime? HireDate { get; set; }

    /// <summary>The employee's job title; at most 256 characters.</summary>
    public string? JobTitle { get; set; }

    /// <summary>The department the employee belongs to; at most 256 characters.</summary>
    public string? Department { get; set; }

    /// <summary>Where the employee works; at most 256 characters.</summary>
    public string? OfficeLocation { get; set; }

    /// <summary>The manager's employee number. May name someone elsewhere in the file.</summary>
    public string? ManagerNumber { get; set; }

    /// <summary>Whether the employee is currently active.</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>The worker type (e.g. Employee, Contractor, Intern), mirroring the HRIS descriptor. Free-form.</summary>
    public string? EmployeeType { get; set; }

    /// <summary>
    /// Further work addresses for this person, semicolon-separated. <c>Email</c> stays the
    /// primary; these are additional addresses the person is known by in other systems — typically ones
    /// left behind by a domain or tenant move. Home and personal addresses do not belong here.
    /// </summary>
    public string? AdditionalEmails { get; set; }

    /// <summary>
    /// The last day the employee keeps access, as <c>YYYY-MM-DD</c>. Required: an imported employee is owned by
    /// Wayd, so no people sync ends its access. Once the day has passed the employee is deactivated, and any user
    /// linked to it with it.
    /// </summary>
    public DateOnly? AccessEndDate { get; set; }

    public ImportEmployeeDto ToImportEmployeeDto()
    {
        Instant? hireDate = HireDate.HasValue
            ? Instant.FromDateTimeUtc(DateTime.SpecifyKind(HireDate.Value, DateTimeKind.Utc))
            : null;

        return new ImportEmployeeDto(
            EmployeeNumber,
            FirstName,
            MiddleName,
            LastName,
            (EmailAddress)Email,
            hireDate,
            JobTitle,
            Department,
            OfficeLocation,
            string.IsNullOrWhiteSpace(ManagerNumber) ? null : ManagerNumber.Trim(),
            IsActive,
            string.IsNullOrWhiteSpace(EmployeeType) ? null : EmployeeType.Trim(),
            [.. CsvList.Split(AdditionalEmails).Select(e => (EmailAddress)e)],
            AccessEndDate?.ToLocalDate());
    }
}

public sealed class ImportEmployeeRequestValidator : CustomValidator<ImportEmployeeRequest>
{
    public ImportEmployeeRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(e => e.EmployeeNumber)
            .NotEmpty()
            .MaximumLength(64);

        RuleFor(e => e.AccessEndDate)
            .NotNull();

        RuleFor(e => e.FirstName)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(e => e.MiddleName)
            .MaximumLength(100);

        RuleFor(e => e.LastName)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(e => e.Email)
            .NotEmpty()
            .MaximumLength(256)
            .Must(email => email.IsValidEmailAddressFormat())
            .WithMessage("'{PropertyName}' is not a valid email address.");

        RuleFor(e => e.JobTitle)
            .MaximumLength(256);

        RuleFor(e => e.Department)
            .MaximumLength(256);

        RuleFor(e => e.OfficeLocation)
            .MaximumLength(256);

        RuleFor(e => e.EmployeeType)
            .MaximumLength(128);

        // Validated before ToImportEmployeeDto runs — the EmailAddress cast there throws on a
        // malformed value, which would surface as a 500 rather than a row-level 422.
        RuleFor(e => e.AdditionalEmails)
            .Must(value => CsvList.Split(value).All(e => e.IsValidEmailAddressFormat()))
                .WithMessage("'{PropertyName}' contains an invalid email address.")
            .Must(value => CsvList.Split(value).All(e => e.Length <= 256))
                .WithMessage("'{PropertyName}' contains an email address longer than 256 characters.");

        RuleFor(e => e)
            .Must(row => !CsvList.Split(row.AdditionalEmails).Contains(row.Email, StringComparer.OrdinalIgnoreCase))
                .WithMessage("'AdditionalEmails' must not repeat the primary Email.")
            .WithName(nameof(ImportEmployeeRequest.AdditionalEmails));
    }
}
