using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Wayd.Common.Application.Identity;
using Wayd.Common.Application.Identity.Bootstrap;
using Wayd.Common.Application.Identity.Tokens;
using Wayd.Common.Application.ModuleManagement.Dtos;
using Wayd.Common.Application.ModuleManagement.Queries;
using Wayd.Infrastructure.RateLimiting;
using Wayd.Web.Api.Extensions;
using Wayd.Web.Api.Models.UserManagement.Users;

namespace Wayd.Web.Api.Controllers.UserManagement;

[Route("api/auth")]
[ApiController]
// AllowAnonymous is applied per action, not to the controller: a controller-level
// AllowAnonymous cannot be narrowed by an action-level Authorize (ASP0026), which would
// silently leave the authenticated logout endpoint open.
public class AuthController(
    ITokenService tokenService,
    IBootstrapTokenService bootstrapTokenService,
    ICurrentUser currentUser,
    IDispatcher dispatcher) : ControllerBase
{
    private readonly IDispatcher _dispatcher = dispatcher;
    private readonly ITokenService _tokenService = tokenService;
    private readonly IBootstrapTokenService _bootstrapTokenService = bootstrapTokenService;
    private readonly ICurrentUser _currentUser = currentUser;

    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.AuthSignIn)]
    [HttpPost("login")]
    [EndpointSummary("Authenticate with username and password.")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<TokenResponse>> Login(LoginCommand command, CancellationToken cancellationToken)
    {
        var response = await _tokenService.GetTokenAsync(command, cancellationToken);
        return Ok(response);
    }

    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.AuthRefresh)]
    [HttpPost("refresh-token")]
    [EndpointSummary("Refresh an expired JWT token.")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<TokenResponse>> RefreshToken(RefreshTokenCommand command, CancellationToken cancellationToken)
    {
        var response = await _tokenService.RefreshTokenAsync(command, cancellationToken);
        return Ok(response);
    }

    [Authorize]
    [HttpPost("logout")]
    [AllowedDuringPasswordChange]
    [EndpointSummary("End the calling device's session server-side.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Logout(LogoutRequest? request, CancellationToken cancellationToken)
    {
        // The subject comes from the validated principal, so this can only ever act on the
        // caller's own account. The refresh token in the body selects which of their sessions
        // to end; it cannot reach another user's, because the store scopes by user id too.
        await _tokenService.LogoutAsync(_currentUser.GetUserId(), request?.RefreshToken, cancellationToken);
        return NoContent();
    }

    [Authorize]
    [HttpPost("logout-all")]
    [AllowedDuringPasswordChange]
    [EndpointSummary("End every session for the calling user, on all devices.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> LogoutAll(CancellationToken cancellationToken)
    {
        await _tokenService.LogoutAllAsync(_currentUser.GetUserId(), cancellationToken);
        return NoContent();
    }

    [Authorize]
    [HttpPost("sessions")]
    [ReadOnlyOperation]
    [EndpointSummary("List the calling user's active sessions.")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<UserSessionResponse>>> GetSessions(
        LogoutRequest? request,
        CancellationToken cancellationToken)
    {
        // POST rather than GET: the caller's refresh token identifies which row is "this
        // device", and a credential belongs in a body, not a query string where it would land
        // in access logs and browser history.
        var sessions = await _tokenService.GetSessions(_currentUser.GetUserId(), request?.RefreshToken, cancellationToken);
        return Ok(sessions);
    }

    [Authorize]
    [HttpDelete("sessions/{sessionId:guid}")]
    [EndpointSummary("Revoke one of the calling user's sessions.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RevokeSession(Guid sessionId, CancellationToken cancellationToken)
    {
        var revoked = await _tokenService.RevokeSession(_currentUser.GetUserId(), sessionId, cancellationToken);

        // 404 covers "already revoked", "expired" and "belongs to someone else" alike, so the
        // response never confirms that another user's session id exists.
        return revoked ? NoContent() : NotFound();
    }

    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.AuthSignIn)]
    [HttpPost("exchange")]
    [EndpointSummary("Exchange an external identity-provider token (e.g., Microsoft Entra ID) for a Wayd JWT.")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<TokenResponse>> Exchange(ExchangeTokenCommand command, CancellationToken cancellationToken)
    {
        var response = await _tokenService.ExchangeTokenAsync(command, cancellationToken);
        return Ok(response);
    }

    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.AuthProviders)]
    [HttpGet("providers")]
    [EndpointSummary("List the authentication providers enabled on this deployment.")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<AuthProvidersResponse>> GetProviders(CancellationToken cancellationToken)
    {
        // Anonymous: the frontend calls this before constructing any OIDC client. Return only public
        // OIDC client metadata (Authority, ClientId, Scopes); never AllowedTenantIds or a secret.
        var response = await _tokenService.GetAuthProviders(cancellationToken);
        return Ok(response);
    }

    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.AuthProviders)]
    [HttpGet("setup/modules")]
    [EndpointSummary("List the modules first-run setup offers.")]
    [EndpointDescription("Each module declared in code with what it requires; isEnabled is the state it is offered in. Reads nothing stored, so it answers the same before and after setup.")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<ModuleDto>>> GetSetupModules(CancellationToken cancellationToken)
    {
        var modules = await _dispatcher.Send(new GetModuleDefinitionsQuery(), cancellationToken);
        return Ok(modules);
    }

    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.AuthSetup)]
    [HttpPost("setup")]
    [EndpointSummary("Create the first admin user using the one-time bootstrap token.")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TokenResponse>> Setup(SetupRequest request, CancellationToken cancellationToken)
    {
        // A refused account leaves the token valid, so a weak password or a typo does not cost the operator a new one.
        var setup = await _bootstrapTokenService.CompleteSetup(request.Token, new CreateUserCommand
        {
            FirstName = request.FirstName,
            LastName = request.LastName,
            Email = request.Email,
            LoginProvider = LoginProviders.Wayd,
            Password = request.Password,
            MustChangePassword = false,
        }, request.Modules, cancellationToken);

        // The setup page probes with an empty token: 409 tells it setup is over, 400 that it is still open.
        if (setup.IsFailure)
        {
            return setup.Error.Reason == FirstRunSetupFailure.AlreadyCompleted
                ? Conflict(ProblemDetailsExtensions.ForConflict(setup.Error.Message, HttpContext))
                : BadRequest(ProblemDetailsExtensions.ForBadRequest(setup.Error.Message, HttpContext));
        }

        var token = await _tokenService.GetTokenAsync(
            new LoginCommand(request.Email, request.Password),
            cancellationToken);

        return Ok(token);
    }
}
