using Mapster;
using Wayd.Common.Domain.Employees;
using Wayd.Common.Domain.Enums;
using Wayd.Common.Domain.Enums.AppIntegrations;
using Wayd.Common.Helpers;

namespace Wayd.Common.Application.Employees.Dtos;

/// <summary>
/// An employee's full profile: name, contact and organizational details, manager and sync source. Returned by the get-
/// employee endpoint.
/// </summary>
public sealed record EmployeeDetailsDto : IMapFrom<Employee>
{
    /// <summary>The employee's unique identifier.</summary>
    public Guid Id { get; set; }

    /// <summary>The employee's short numeric key, unique across employees.</summary>
    public int Key { get; set; }

    /// <summary>First and last name, for display.</summary>
    public required string DisplayName { get; set; }

    /// <summary>The complete name: title, first, middle and last names, and suffix, where present.</summary>
    public required string FullName { get; set; }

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

    /// <summary>When the employee was hired, or null when unknown.</summary>
    public Instant? HireDate { get; set; }

    /// <summary>The employee's primary work email address.</summary>
    public required string Email { get; set; }

    /// <summary>
    /// Every work address this person is known by, <c>email</c> included as the primary. Used to match them
    /// against systems still referencing an address they have moved away from.
    /// </summary>
    /// <remarks>
    /// Populated by the active people connector (or the employee import).
    /// </remarks>
    public List<EmployeeEmailDto> Emails { get; set; } = [];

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
    /// Who writes the employee's details: <c>Owned</c> when Wayd's admins do, <c>Managed</c> when a people sync
    /// does. A managed employee is read-only in Wayd; change it in its people system.
    /// </summary>
    public Ownership Ownership { get; set; }

    /// <summary>The kind of people system that manages the employee, or null when Wayd owns it.</summary>
    public Connector? Connector { get; set; }

    /// <summary>
    /// The last day an employee Wayd owns keeps access; it is deactivated once the day has passed. Null for a
    /// managed employee, whose people system decides when its access ends.
    /// </summary>
    public LocalDate? AccessEndDate { get; set; }

    public void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<Employee, EmployeeDetailsDto>()
            .Map(dest => dest.DisplayName, src => StringHelpers.Concat(src.Name.FirstName, src.Name.LastName))
            .Map(dest => dest.FullName, src => StringHelpers.Concat(src.Name.Title, src.Name.FirstName, src.Name.MiddleName, src.Name.LastName, src.Name.Suffix))
            .Map(dest => dest.FirstName, src => src.Name.FirstName)
            .Map(dest => dest.MiddleName, src => src.Name.MiddleName)
            .Map(dest => dest.LastName, src => src.Name.LastName)
            .Map(dest => dest.Suffix, src => src.Name.Suffix)
            .Map(dest => dest.Title, src => src.Name.Title)
            .Map(dest => dest.Email, src => src.Email.Value)
            .Map(dest => dest.Ownership, src => src.OwnershipInfo.Ownership)
            .Map(dest => dest.Connector, src => src.OwnershipInfo.Ownership == Ownership.Managed ? src.OwnershipInfo.Connector : null)
            .Map(dest => dest.Manager, src => src.Manager == null ? null : EmployeeNavigationDto.From(src.Manager));
    }
}
