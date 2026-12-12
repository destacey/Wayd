using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NodaTime;
using Wayd.Infrastructure.Auth.Local;
using Wayd.Infrastructure.Auth.Permissions;
using Wayd.Infrastructure.Identity;

namespace Wayd.Infrastructure.Auth.PersonalAccessToken;

/// <summary>
/// Authenticates a personal access token (PAT) sent in the x-api-key header. A request without the header gets
/// no result rather than a failure, so a caller using another scheme is not logged as failing this one.
/// </summary>
public class PersonalAccessTokenAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    private readonly WaydDbContext _dbContext;
    private readonly ITokenHashingService _tokenHashingService;
    private readonly IDateTimeProvider _dateTimeProvider;
    private readonly LastSeenWriter _lastSeenWriter;
    private readonly IConfiguration _configuration;
    private readonly ILogger<PersonalAccessTokenAuthenticationHandler> _logger;

    public PersonalAccessTokenAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory loggerFactory,
        UrlEncoder encoder,
        WaydDbContext dbContext,
        ITokenHashingService tokenHashingService,
        IDateTimeProvider dateTimeProvider,
        LastSeenWriter lastSeenWriter,
        IConfiguration configuration)
        : base(options, loggerFactory, encoder)
    {
        _dbContext = dbContext;
        _tokenHashingService = tokenHashingService;
        _dateTimeProvider = dateTimeProvider;
        _lastSeenWriter = lastSeenWriter;
        _configuration = configuration;
        _logger = loggerFactory.CreateLogger<PersonalAccessTokenAuthenticationHandler>();
    }

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(AuthConstants.ApiKeyHeaderName, out var apiKeyHeaderValues))
        {
            return AuthenticateResult.NoResult();
        }

        var providedToken = apiKeyHeaderValues.FirstOrDefault();
        if (string.IsNullOrWhiteSpace(providedToken))
        {
            _logger.LogWarning("Personal access token header present but empty");
            return AuthenticateResult.Fail("API key header present but empty.");
        }

        try
        {
            // The first 8 characters are the token's indexed identifier; the full token is checked by hash below.
            string tokenIdentifier = providedToken.Length >= 8
                ? providedToken.Substring(0, 8)
                : providedToken;

            var now = _dateTimeProvider.Now;

            var potentialTokens = await _dbContext.PersonalAccessTokens
                .Where(t => t.TokenIdentifier == tokenIdentifier
                         && t.RevokedAt == null
                         && t.ExpiresAt > now)
                .AsNoTracking()
                .ToListAsync();

            var matchingToken = potentialTokens
                .FirstOrDefault(t => _tokenHashingService.VerifyToken(providedToken, t.TokenIdentifier, t.TokenHash));

            if (matchingToken == null)
            {
                _logger.LogWarning("Personal access token not found or invalid");
                return AuthenticateResult.Fail("Invalid or expired token.");
            }

            var validationResult = matchingToken.ValidateForUse(now);
            if (validationResult.IsFailure)
            {
                _logger.LogWarning("Personal access token validation failed: {Error}", validationResult.Error);
                return AuthenticateResult.Fail(validationResult.Error);
            }

            var user = await _dbContext.Users
                .Include(u => u.Employee)
                .FirstOrDefaultAsync(u => u.Id == matchingToken.UserId);

            if (user == null || !user.IsActive)
            {
                _logger.LogWarning("User not found or inactive for token. UserId: {UserId}", matchingToken.UserId);
                return AuthenticateResult.Fail("User not found or inactive.");
            }

            _lastSeenWriter.RecordTokenUse(matchingToken.Id, now);

            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id),
                new Claim(ClaimTypes.Name, user.UserName ?? user.Email ?? "Unknown"),
                new Claim("AuthenticationType", "PersonalAccessToken"),
                new Claim("TokenId", matchingToken.Id.ToString())
            };

            if (!string.IsNullOrWhiteSpace(user.Email))
            {
                claims.Add(new Claim(ClaimTypes.Email, user.Email));
            }

            // Read from the user on every request, never stored on the token: a copy frozen at creation would
            // miss a later link and keep a stale employee after an admin re-links the user.
            if (user.EmployeeId.HasValue)
            {
                claims.Add(new Claim("EmployeeId", user.EmployeeId.Value.ToString()));
            }

            // Narrows every permission check for the request (TokenScopeAccess); the user's permissions are still read
            // from the database, so a scope never grants one they lack.
            claims.Add(new Claim(TokenScopes.ClaimType, matchingToken.Scope.ToScopeString()));

            // An administrator's reset leaves the user's tokens in place, so they are held to replacing the password
            // as the user's sign-in is (PasswordChangeRequirement).
            if (PasswordChangeRequirement.AppliesTo(user))
            {
                claims.Add(new Claim(PasswordChangeRequirement.ClaimType, "true"));
            }

            var identity = new ClaimsIdentity(claims, Scheme.Name);
            var principal = new ClaimsPrincipal(identity);
            var ticket = new AuthenticationTicket(principal, HubTicketProperties(now, matchingToken.ExpiresAt), Scheme.Name);

            if (_logger.IsEnabled(LogLevel.Debug))
            {
                _logger.LogDebug(
                    "Personal access token authentication succeeded. UserId: {UserId}, UserEmail: {UserEmail}, TokenId: {TokenId}, TokenName: {TokenName}",
                    user.Id, user.Email, matchingToken.Id, matchingToken.Name);
            }

            return AuthenticateResult.Success(ticket);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Exception during personal access token authentication");
            return AuthenticateResult.Fail("Authentication failed.");
        }
    }

    /// <summary>
    /// The ticket properties for a request: on a hub request, an expiry one Wayd JWT lifetime away, or the token's
    /// own expiry if that is sooner; elsewhere none.
    /// </summary>
    /// <remarks>
    /// A hub connection lasts as long as its ticket (<c>PresenceHub.ConfigureConnections</c>), and a token's ticket
    /// otherwise never expires, so a connection made with one would never be closed or asked again whether its
    /// records still admit the user. With an expiry it is closed then, unless the client refreshes it with the
    /// token, which authenticates the token again and re-checks the connection. A REST request is authorized on
    /// its own each time and needs none.
    /// </remarks>
    private AuthenticationProperties? HubTicketProperties(Instant now, Instant tokenExpiresAt)
    {
        if (!Request.Path.StartsWithSegments(ServiceEndpoints.HubsPathPrefix))
            return null;

        var minutes = _configuration.GetSection(LocalJwtSettings.SectionName).Get<LocalJwtSettings>()?.TokenExpirationInMinutes
            ?? new LocalJwtSettings().TokenExpirationInMinutes;

        return new AuthenticationProperties
        {
            ExpiresUtc = Instant.Min(now.Plus(Duration.FromMinutes(minutes)), tokenExpiresAt).ToDateTimeOffset(),
        };
    }
}
