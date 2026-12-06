using Wayd.Common.Application.Employees.Commands;

namespace Wayd.Web.Api.Models.Organizations.Employees;

/// <summary>Releases an employee from its people sync to Wayd's admins.</summary>
public sealed record ReleaseEmployeeRequest
{
    /// <summary>
    /// The last day the employee keeps access, in <c>YYYY-MM-DD</c> form: today or later in the system's time zone.
    /// Required, as for every employee Wayd owns. Once the day has passed the employee is deactivated, and any user
    /// linked to it with it.
    /// </summary>
    public LocalDate? AccessEndDate { get; set; }

    /// <summary>Builds the command for the employee with the given id; the validator has required the date.</summary>
    public ReleaseEmployeeCommand ToReleaseEmployeeCommand(Guid id) => new(id, AccessEndDate!.Value);
}

/// <summary>Requires an access end date.</summary>
public sealed class ReleaseEmployeeRequestValidator : CustomValidator<ReleaseEmployeeRequest>
{
    public ReleaseEmployeeRequestValidator()
    {
        RuleFor(e => e.AccessEndDate)
            .NotNull();
    }
}
