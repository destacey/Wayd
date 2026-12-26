using CSharpFunctionalExtensions;
using Wayd.Common.Application.Identity.Elevation;
using Wayd.Common.Application.Interfaces;
using Wayd.Web.Api.Extensions;
using Wayd.Web.Api.Models.UserManagement.Elevation;

namespace Wayd.Web.Api.Controllers.UserManagement;

/// <summary>
/// The current user's timed admin access to hidden records. Every change needs a sign-in to the web app, so a token
/// can neither turn the access on nor use it.
/// </summary>
[Route("api/user-management/elevation")]
[ApiController]
public class ElevationController(IAccessElevationService elevationService, ICurrentUser currentUser) : ControllerBase
{
    private const string WebAppOnly = "Answers 403 unless the caller is signed in to the web app.";

    private readonly IAccessElevationService _elevationService = elevationService;
    private readonly ICurrentUser _currentUser = currentUser;

    [HttpGet]
    [EndpointSummary("Get what the current user can elevate, and their elevation when one is active.")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<AccessElevationDto>> Get(CancellationToken cancellationToken) =>
        Ok(await _elevationService.GetElevation(_currentUser.GetUserId(), cancellationToken));

    [HttpPost]
    [EndpointSummary("Turn on the current user's admin access to hidden records in the chosen areas.")]
    [EndpointDescription("It ends by itself after the duration, applies in every browser the user is signed in to, and is recorded in their activity with the reason. " + WebAppOnly)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<AccessElevationDto>> Start([FromBody] StartElevationRequest request, CancellationToken cancellationToken) =>
        WebAppSession.IsCurrent(HttpContext)
            ? ElevationOrError(await _elevationService.StartElevation(_currentUser.GetUserId(), request.ToStartElevationCommand(), cancellationToken))
            : WebAppSessionRequired();

    [HttpPost("areas")]
    [EndpointSummary("Add areas to the current user's active elevation.")]
    [EndpointDescription("When it ends does not change. " + WebAppOnly)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<AccessElevationDto>> AddAreas([FromBody] AddElevationAreasRequest request, CancellationToken cancellationToken) =>
        WebAppSession.IsCurrent(HttpContext)
            ? ElevationOrError(await _elevationService.AddElevationAreas(_currentUser.GetUserId(), request.Areas, cancellationToken))
            : WebAppSessionRequired();

    [HttpDelete]
    [EndpointSummary("End the current user's elevation now.")]
    [EndpointDescription("Ends it in every browser. Answers 204 when none is active. " + WebAppOnly)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult> End(CancellationToken cancellationToken)
    {
        if (!WebAppSession.IsCurrent(HttpContext))
            return WebAppSessionRequired();

        await _elevationService.EndElevation(_currentUser.GetUserId(), cancellationToken);
        return NoContent();
    }

    private ActionResult<AccessElevationDto> ElevationOrError(Result<AccessElevationDto> result) =>
        result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(result.ToBadRequestObject(HttpContext));

    private ObjectResult WebAppSessionRequired() =>
        Problem(statusCode: StatusCodes.Status403Forbidden, detail: "Admin access can be turned on or off only while signed in to Wayd.");
}
