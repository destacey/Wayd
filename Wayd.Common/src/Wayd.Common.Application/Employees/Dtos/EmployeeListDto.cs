using Mapster;
using Wayd.Common.Domain.Employees;
using Wayd.Common.Domain.Enums;
using Wayd.Common.Helpers;

namespace Wayd.Common.Application.Employees.Dtos;

/// <summary>
/// An employee as listed in the employee directory: name, contact and organizational details and manager.
/// </summary>
public sealed record EmployeeListDto : IMapFrom<Employee>
{
    /// <summary>The employee's unique identifier.</summary>
    public Guid Id { get; set; }

    /// <summary>The employee's short numeric key, unique across employees.</summary>
    public int Key { get; set; }

    /// <summary>First and last name, for display.</summary>
    public required string DisplayName { get; set; }

    /// <summary>The employee's first name.</summary>
    public required string FirstName { get; set; }

    /// <summary>The employee's middle name, or null when none is recorded.</summary>
    public string? MiddleName { get; set; }

    /// <summary>The employee's last name.</summary>
    public required string LastName { get; set; }

    /// <summary>Name suffix such as "Jr." or "III", or null when none is recorded.</summary>
    public string? Suffix { get; set; }

    /// <summary>Personal title such as "Dr." or "Ms.", or null when none is recorded. Not the job title.</summary>
    public string? Title { get; set; }

    /// <summary>The employee's number, unique across employees: from its people system when one manages it, otherwise set by an admin.</summary>
    public required string EmployeeNumber { get; set; }

    /// <summary>The employee's primary work email address.</summary>
    public required string Email { get; set; }

    /// <summary>The employee's job title, or null when none is recorded.</summary>
    public string? JobTitle { get; set; }

    /// <summary>The employee's department, or null when none is recorded.</summary>
    public string? Department { get; set; }

    /// <summary>The employee's office location, or null when none is recorded.</summary>
    public string? OfficeLocation { get; set; }

    /// <summary>The employee's manager, or null when none is recorded.</summary>
    public EmployeeNavigationDto? Manager { get; set; }

    /// <summary>
    /// Whether the employee is currently active.
    /// </summary>
    public bool IsActive { get; set; }

    /// <summary>The working relationship, such as "Regular Employee" or "Contractor": free text from the people system or an admin; null when not given.</summary>
    public string? EmployeeType { get; set; }

    /// <summary>
    /// Who writes the employee's details: <c>Owned</c> when Wayd's admins do, <c>Managed</c> when a people sync does.
    /// </summary>
    public Ownership Ownership { get; set; }

    /// <summary>The last day an employee Wayd owns keeps access; null for a managed employee.</summary>
    public LocalDate? AccessEndDate { get; set; }

    public void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<Employee, EmployeeListDto>()
            .Map(dest => dest.Ownership, src => src.OwnershipInfo.Ownership)
            .Map(dest => dest.DisplayName, src => StringHelpers.Concat(src.Name.FirstName, src.Name.LastName))
            .Map(dest => dest.FirstName, src => src.Name.FirstName)
            .Map(dest => dest.MiddleName, src => src.Name.MiddleName)
            .Map(dest => dest.LastName, src => src.Name.LastName)
            .Map(dest => dest.Suffix, src => src.Name.Suffix)
            .Map(dest => dest.Title, src => src.Name.Title)
            .Map(dest => dest.Email, src => src.Email.Value)
            .Map(dest => dest.Manager, src => src.Manager == null ? null : EmployeeNavigationDto.From(src.Manager));
    }
}
