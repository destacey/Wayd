namespace Wayd.Common.Application.Identity.Tokens;

/// <summary>Tokens issued for a local Wayd account by signing in or refreshing.</summary>
/// <param name="Token">The JWT access token, sent as a bearer token on API requests.</param>
/// <param name="RefreshToken">Token to send with <c>token</c> to obtain new tokens once the access token expires.</param>
/// <param name="TokenExpiresAt">When the access token expires, in UTC.</param>
/// <param name="MustChangePassword">Whether the user must change a temporary password before using the app.</param>
public sealed record TokenResponse(string Token, string RefreshToken, DateTime TokenExpiresAt, bool MustChangePassword);
