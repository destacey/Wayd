using Microsoft.AspNetCore.Authorization;
using Wayd.Common.Application.Search;
using Wayd.Common.Application.Search.Dtos;
using Wayd.Web.Api.Extensions;

namespace Wayd.Web.Api.Controllers;

/// <summary>
/// Finds records by name across the modules, and some by key, for the app's global search box and for agents that know a
/// record only by what the user called it.
/// </summary>
/// <remarks>
/// Its tool is offered on every connection, whatever toolsets it chose, since a task in any area may start from a
/// name.
/// </remarks>
[Route("api/search")]
[ApiController]
[Authorize]
[McpTools("wayd-users")]
public class SearchController(IDispatcher dispatcher) : ControllerBase
{
    private readonly IDispatcher _dispatcher = dispatcher;

    /// <summary>Searches every module for records whose name, or for some kinds key, contains <paramref name="query"/>.</summary>
    /// <param name="query">The text to find in a record's name, or for some kinds its key, 2 to 256 characters.</param>
    /// <param name="cancellationToken">A token to cancel the search.</param>
    /// <param name="maxResultsPerCategory">The most matches to return for each kind of record, 1 to 25; 5 by default.</param>
    [HttpGet]
    [EndpointSummary("Global search across all modules.")]
    [EndpointDescription(
        "Finds records containing `query`, ignoring case. Work items (title or key), workspaces (name or key), teams and teams of teams (name or code), planning interval teams (name or code) and projects (name or key) match on either; planning intervals, their iterations and objectives, sprints, roadmaps, portfolios, programs and strategic initiatives match on name only, so their numeric keys are never found; employees match on first name or last name, each on its own, so search one name rather than the full name. Inactive teams and employees are left out. Returns only the kinds you may view, and only kinds with a match, each as a category with its first `maxResultsPerCategory` matches and its `totalCount`. Each match gives its `title`, `entityType`, `key`, and for some kinds `auxKey`: a `WorkItem`'s `auxKey` is its workspace's key, and the work item get tool takes both; a `Team` or `TeamOfTeams` has its code as `key` and the numeric key its get tool takes as `auxKey`; a `PlanningIntervalIteration` or `PlanningIntervalObjective` has its planning interval's key as `auxKey`; a `PiTeam` has `{planningIntervalKey}|{teamCode}`, the code in lower case. Other kinds' `key` is the `idOrKey` their get tool takes; a sprint comes back as `entityType` `Iteration`. Incidents, products and releases are not searched: list them with their own tools.")]
    [McpTool("Search_Records", "Search Wayd records")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<GlobalSearchResultDto>> Search(
        [FromQuery] string query, CancellationToken cancellationToken, [FromQuery] int maxResultsPerCategory = 5)
    {
        var result = await _dispatcher.Send(
            new GlobalSearchQuery(query, maxResultsPerCategory), cancellationToken);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(result.ToBadRequestObject(HttpContext));
    }
}
