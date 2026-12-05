using CsvHelper;
using Wayd.Common.Application.Employees.Dtos;
using Wayd.Common.Extensions;

namespace Wayd.Web.Api.Models.Organizations.Employees;

/// <summary>
/// A single CSV row for the employee number import: one employee already in Wayd, and the number it is to have.
/// The employee is found by <c>CurrentEmployeeNumber</c>, by <c>Email</c>, or by both, which must then name the
/// same employee.
/// </summary>
[CsvRecord]
public sealed partial class ImportEmployeeNumberRequest
{
    /// <summary>
    /// The caller's own key for this row, unique within the file (case-insensitively). Results are
    /// reported against it. Leave a cell blank and the row is known by its position instead, but the column
    /// itself must be in the file.
    /// </summary>
    public string? ImportId { get; set; }

    /// <summary>The number the employee has now. Needed when <c>Email</c> is blank.</summary>
    public string? CurrentEmployeeNumber { get; set; }

    /// <summary>Any work address the employee is known by. Needed when <c>CurrentEmployeeNumber</c> is blank.</summary>
    public string? Email { get; set; }

    /// <summary>
    /// The number the employee is to have, at most 64 characters. No other employee may have it, and no two rows
    /// may give the same one. An employee that already has it is left unchanged.
    /// </summary>
    public string NewEmployeeNumber { get; set; } = default!;

    public ImportEmployeeNumberChangeDto ToImportEmployeeNumberChangeDto() => new(
        string.IsNullOrWhiteSpace(CurrentEmployeeNumber) ? null : CurrentEmployeeNumber.Trim(),
        string.IsNullOrWhiteSpace(Email) ? null : (EmailAddress)Email.Trim(),
        NewEmployeeNumber.Trim());
}

public sealed class ImportEmployeeNumberRequestValidator : CustomValidator<ImportEmployeeNumberRequest>
{
    public ImportEmployeeNumberRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(r => r)
            .Must(r => !string.IsNullOrWhiteSpace(r.CurrentEmployeeNumber) || !string.IsNullOrWhiteSpace(r.Email))
            .WithMessage("Either 'CurrentEmployeeNumber' or 'Email' is required to find the employee.")
            .WithName(nameof(ImportEmployeeNumberRequest.CurrentEmployeeNumber));

        RuleFor(r => r.CurrentEmployeeNumber)
            .MaximumLength(256);

        // Validated before ToImportEmployeeNumberChangeDto runs: the EmailAddress cast there throws on a
        // malformed value, which would surface as a 500 rather than a row-level 422.
        RuleFor(r => r.Email)
            .MaximumLength(256)
            .Must(email => email!.Trim().IsValidEmailAddressFormat())
            .WithMessage("'{PropertyName}' is not a valid email address.")
            .When(r => !string.IsNullOrWhiteSpace(r.Email));

        RuleFor(r => r.NewEmployeeNumber)
            .NotEmpty()
            .MaximumLength(64);
    }
}
