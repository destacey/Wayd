using Wayd.Common.Application.Dtos;
using Wayd.Organization.Application.Models;

namespace Wayd.Organization.Application.Teams.Dtos;

/// <summary>An employee's membership of a team, with every role they hold on it.</summary>
public record TeamMemberDto
{
    /// <summary>The employee who is the member.</summary>
    public required TeamMemberEmployeeDto Employee { get; set; }
    /// <summary>The team or team of teams they are a member of.</summary>
    public required TeamNavigationDto Team { get; set; }
    /// <summary>The team member roles they hold on the team, ordered by name.</summary>
    public required IReadOnlyList<NavigationDto> Roles { get; set; }
}

/// <summary>The employee on a team membership, with the contact details shown in a team's member list.</summary>
public record TeamMemberEmployeeDto
{
    /// <summary>The employee's id.</summary>
    public Guid Id { get; set; }
    /// <summary>The employee's numeric key, an alternate identifier.</summary>
    public int Key { get; set; }
    /// <summary>The employee's full name, first name then last.</summary>
    public required string Name { get; set; }
    /// <summary>The employee's email address.</summary>
    public string? Email { get; set; }
    /// <summary>The employee's job title, or null when none is recorded.</summary>
    public string? JobTitle { get; set; }
}
