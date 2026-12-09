namespace Wayd.Common.Application.Identity.Tokens;

/// <summary>Exchanges a local account's refresh token for a new access token and a new refresh token.</summary>
/// <param name="Token">The access token being renewed; it may already have expired.</param>
/// <param name="RefreshToken">The refresh token issued with it. It is rotated: the response carries its replacement.</param>
public sealed record RefreshTokenCommand(string Token, string RefreshToken);
