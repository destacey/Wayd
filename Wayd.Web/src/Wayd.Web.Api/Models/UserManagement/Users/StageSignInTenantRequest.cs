namespace Wayd.Web.Api.Models.UserManagement.Users;

/// <summary>Sets the Microsoft Entra tenant that a Microsoft Entra ID user with no active identity link signs in from next.</summary>
public sealed record StageSignInTenantRequest
{
    /// <summary>
    /// The tenant the user signs in from. Optional when the Entra provider allows a single tenant.
    /// </summary>
    public string? TenantId { get; set; }
}
