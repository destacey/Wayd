namespace Wayd.Web.Api.Models.Organizations.Teams;

/// <summary>Adds an employee to a team or team of teams with one or more roles. Adding someone who is already a member adds the roles; a role they already hold there is refused. Membership does not allocate their time.</summary>
/// <param name="EmployeeId">Id of the employee to add; the employee must be active.</param>
/// <param name="RoleIds">Ids of the team member roles to give the employee; at least one.</param>
public sealed record AddTeamMemberRequest(Guid EmployeeId, IReadOnlyList<Guid> RoleIds);

/// <summary>Replaces a member's roles on a team or team of teams.</summary>
/// <param name="RoleIds">Ids of every team member role the member should hold; roles left out are removed. At least one: to take the member off the team, remove them instead.</param>
public sealed record UpdateTeamMemberRequest(IReadOnlyList<Guid> RoleIds);
