using Wayd.Common.Application.Identity.Elevation.Dtos;
using Wayd.Common.Application.Identity.Elevation.Queries;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.Models;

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
    [EndpointDescription(
        "`area` keeps what covered that area, whether from the start or added later. `filter` narrows and `sort` orders by `startedAt` and `person`, in Gridify syntax (`person=<id>,startedAt>=2026-03-01T00:00:00Z`; `person asc,startedAt desc`). A person is matched by id and sorted by name, anyone without a name after every name. A field, value or syntax the list does not take fails with a 422.")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<PagedResponse<RecordedElevationDto>>> GetHistory(
        [FromQuery] ElevationArea? area = null,
        [FromQuery] int page = PageRequest.FirstPage,
        [FromQuery] int pageSize = PageSizes.Default,
        [FromQuery] string? filter = null,
        [FromQuery] string? sort = null,
        CancellationToken cancellationToken = default) =>
        Ok(await _dispatcher.Send(
            new GetElevationHistoryQuery(new PageRequest(page, pageSize), area, filter, sort), cancellationToken));

    [HttpGet("history/filter-options")]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.AccessElevations)]
    [EndpointSummary("List the people the history names, for its filter.")]
    [EndpointDescription(
        "The distinct values `field` holds across the history, each with the `value` to send as `field=value` in the history's `filter` and the `label` to show for it. `field` must be `person`. People are in name order, those without a name last. `search` keeps the labels containing it, ignoring case. At most `limit` values (1 to 200, 100 by default) are returned; `hasMore` is true when more match, so narrow them with `search`. An unknown field fails with a 422.")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<ListFilterOptionsDto>> GetHistoryFilterOptions(
        [FromQuery] string? field = null,
        [FromQuery] string? search = null,
        [FromQuery] int limit = 100,
        CancellationToken cancellationToken = default) =>
        Ok(await _dispatcher.Send(new GetElevationHistoryFilterOptionsQuery(field, search, limit), cancellationToken));
}
