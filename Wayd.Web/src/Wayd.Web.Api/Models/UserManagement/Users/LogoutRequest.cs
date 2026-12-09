namespace Wayd.Web.Api.Models.UserManagement.Users;

/// <summary>
/// Identifies which of the caller's sessions a request concerns. Optional, but a request that
/// omits it does less: logout revokes nothing, and the sessions list cannot mark "this device".
/// Use <c>logout-all</c> to end every session.
/// </summary>
public sealed record LogoutRequest
{
    /// <summary>The refresh token of the session the request is made from. When omitted, logout revokes nothing and the session list marks no session as the current device.</summary>
    public string? RefreshToken { get; set; }
}
