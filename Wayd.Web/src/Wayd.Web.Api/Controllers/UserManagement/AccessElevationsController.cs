using Wayd.Common.Application.Identity.Elevation.Dtos;
using Wayd.Common.Application.Identity.Elevation.Queries;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.Models;
using Wayd.Web.Api.Extensions;

namespace Wayd.Web.Api.Controllers.UserManagement;

/// <summary>Everyone's timed admin access, now and in the past. Read-only.</summary>
[Route("api/user-management/access-elevations")]
[ApiController]
public class AccessElevationsController(IDispatcher dispatcher) : ControllerBase
{
    private readonly IDispatcher _dispatcher = dispatcher;

    [HttpGet("active")]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.AccessElevations)]
    [EndpointSummary("Get everyone's admin access that is on now, the first to end first.")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<RecordedElevationDto>>> GetActive(CancellationToken cancellationToken) =>
        Ok(await _dispatcher.Send(new GetActiveElevationsQuery(), cancellationToken));

    [HttpGet("history")]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.AccessElevations)]
    [EndpointSummary("Get a page of everyone's admin access that has ended, the last started first.")]
    [EndpointDescription("`from` keeps what started at or after it, and `to` what started before it.")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<PagedResponse<RecordedElevationDto>>> GetHistory(
        [FromQuery] Guid? userId,
        [FromQuery] ElevationArea? area,
        [FromQuery] Instant? from,
        [FromQuery] Instant? to,
        [FromQuery] int page = PageRequest.FirstPage,
        [FromQuery] int pageSize = PageSizes.Default,
        CancellationToken cancellationToken = default)
    {
        var result = await _dispatcher.Send(
            new GetElevationHistoryQuery(new PageRequest(page, pageSize), userId, area, from, to), cancellationToken);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(result.ToBadRequestObject(HttpContext));
    }

    [HttpGet("filters")]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.AccessElevations)]
    [EndpointSummary("Get the people and areas the history can be narrowed to.")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<ElevationHistoryFiltersDto>> GetFilters(CancellationToken cancellationToken) =>
        Ok(await _dispatcher.Send(new GetElevationHistoryFiltersQuery(), cancellationToken));
}
