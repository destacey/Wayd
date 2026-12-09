namespace Wayd.Common.Application.Identity.Tokens;

/// <summary>Credentials for signing in to a local Wayd account, exchanged for an access token and a refresh token.</summary>
/// <param name="UserName">The account's user name.</param>
/// <param name="Password">The account's password.</param>
public sealed record LoginCommand(string UserName, string Password);
