namespace Wayd.Web.Api.Models.UserManagement.Profiles;

/// <summary>What the signed-in user may do through this request, returned by the profile permissions endpoint.</summary>
/// <param name="Permissions">The permission names the request can use, such as <c>Permissions.Projects.Update</c>: the user's permissions, narrowed by the scope of the token the request was made with.</param>
/// <param name="EmployeeId">Id of the employee linked to the user, or null when the user has no linked employee.</param>
public sealed record UserPermissionsResponse(List<string> Permissions, Guid? EmployeeId);
