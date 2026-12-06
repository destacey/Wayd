using Wayd.Common.Application.Employees.Commands;

namespace Wayd.Web.Api.Models.Organizations.Employees;

/// <summary>Gives an inactive employee Wayd owns its access back.</summary>
public sealed record ActivateEmployeeRequest
{
    /// <summary>
    /// A new last day of access, in <c>YYYY-MM-DD</c> form: today or later in the system's time zone. Omit it to keep
    /// the employee's current access end date, which must not have passed.
    /// </summary>
    public LocalDate? AccessEndDate { get; set; }

    /// <summary>Builds the command for the employee with the given id.</summary>
    public ActivateEmployeeCommand ToActivateEmployeeCommand(Guid id) => new(id, AccessEndDate);
}
