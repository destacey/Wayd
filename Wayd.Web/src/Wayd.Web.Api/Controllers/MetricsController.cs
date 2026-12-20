using Microsoft.AspNetCore.Authorization;
using Wayd.Common.Application.Metrics;
using Wayd.Common.Application.Metrics.Dtos;
using Wayd.Common.Application.Metrics.Queries;
using Wayd.Common.Application.Metrics.Commands;
using Wayd.Web.Api.Extensions;
using Wayd.Web.Api.Models.Metrics;

namespace Wayd.Web.Api.Controllers;

/// <summary>
/// The metric set of a record: the metrics its page shows, in order, and how each is read. Only teams have one so
/// far.
/// </summary>
/// <remarks>
/// Needs only a signed-in account: every action asks the record's own subject type what the caller may read and
/// change, from the record as it is now. A record the caller cannot read is 404, never 403. The tools are in the
/// Teams toolset while teams are the only records with a metric set.
/// </remarks>
[Route("api/metrics/{subjectType}/{subjectId:guid}")]
[ApiController]
[Authorize]
[McpTools(McpToolset.Teams, "wayd-teams")]
public class MetricsController(IDispatcher dispatcher) : ControllerBase
{
    private const string SubjectDocs =
        "`subjectType` names the kind of record — `organization.team` for a team; a team of teams has no metric set and returns 404 — and `subjectId` is the record's id. A `subjectType` that takes no metric set returns 400. Returns 404 when the record does not exist or you cannot read it.";

    private const string SetDocs =
        "A team shows its organization's default set for its methodology until it saves a set of its own, so a methodology change, or a change to the organization's defaults, changes its metrics; once saved, its set is kept until it returns to the default. A metric applies to the team's operating model in effect now: a saved sprint metric on a team that has left Scrum is marked as no longer applying and has no value, while the team's reports keep its history.";

    private const string ManageDocs =
        "Needs membership, in any role, of the team or of a team of teams above it, or `Permissions.Kpis.Administer`; returns 403 otherwise. Returns 409 when someone else changed the set at the same moment.";

    private readonly IDispatcher _dispatcher = dispatcher;

    [HttpGet]
    [McpTool("Metrics_GetMetricSet", "Get a team's metric set")]
    [EndpointSummary("Get a record's metric set.")]
    [EndpointDescription(
        $"{SubjectDocs} {SetDocs} Returns whether you may change it (`canManage`), whether it follows the default set (`isDefault`), the metrics it shows in order and the ones it could add (`available`). Each metric gives its `code`, `unit`, whether the home page shows it (`showOnHome`), whether it still applies (`applies`), and the `window` and `sampling` it is read with, each flagged when it is the metric's default; `windowSetting` gives the windows it may be set to, and a metric with no `sampling` takes none.")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MetricSetDto>> GetMetricSet(string subjectType, Guid subjectId, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(new GetMetricSetQuery(subjectType, subjectId), cancellationToken);

        if (result.IsFailure)
            return BadRequest(result.ToBadRequestObject(HttpContext));

        return result.Value is not null ? Ok(result.Value) : NotFound();
    }

    [HttpGet("values")]
    [McpTool("Metrics_GetMetricValues", "Get a team's metric values")]
    [EndpointSummary("Get the values of a record's metrics, as its page shows them.")]
    [EndpointDescription(
        $"{SubjectDocs} Computes each metric of the record's set, in the set's order, over the `window` and with the `sampling` Metrics_GetMetricSet gives it. `value` is in the metric's unit: a ratio (predictability, say/do) as a fraction from 0 to 1, a duration (cycle time, oldest item age) in days, an amount (velocity, throughput, work in progress) in `sizingMethod` — story points, effort, size, or items under `Count`. Amounts follow the team's sizing method now; sprints sized another way are left out. `sampleSize` is how many items, sprints or cadence periods the value was computed over. A metric with no value gives `noValueReason` instead, such as no sprint completed in the window or a metric that no longer applies. Work counts for the team an item is on now.")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<List<MetricValueDto>>> GetMetricValues(string subjectType, Guid subjectId, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(new GetMetricValuesQuery(subjectType, subjectId), cancellationToken);

        if (result.IsFailure)
            return BadRequest(result.ToBadRequestObject(HttpContext));

        return result.Value is not null ? Ok(result.Value) : NotFound();
    }

    [HttpPut]
    [McpTool("Metrics_SaveMetricSet", "Choose a team's metrics")]
    [EndpointSummary("Choose the metrics a record shows, their order, and how each is read.")]
    [EndpointDescription(
        $"{SubjectDocs} {SetDocs} Replaces the set with `metrics`, in order: send every metric that stays, with its settings. Leave a metric's `window` or `sampling` out to read it with the metric's default. List the codes and the settings each takes with Metrics_GetMetricSet. Saving keeps the set even when it equals the default; use Metrics_ResetMetricSet to follow the default again. {ManageDocs}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult> SaveMetricSet(string subjectType, Guid subjectId, [FromBody] SaveMetricSetRequest request, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(request.ToSaveMetricSetCommand(subjectType, subjectId), cancellationToken);

        return result.IsSuccess ? NoContent() : ErrorResult(result.Error);
    }

    [HttpDelete]
    [McpTool("Metrics_ResetMetricSet", "Return a team to its default metrics")]
    [EndpointSummary("Return a record to its default metric set.")]
    [EndpointDescription(
        $"{SubjectDocs} {SetDocs} Drops the record's saved set, so it shows its default set again and follows it as it changes. Succeeds, changing nothing, when it has no saved set. {ManageDocs}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult> ResetMetricSet(string subjectType, Guid subjectId, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(new ResetMetricSetCommand(subjectType, subjectId), cancellationToken);

        return result.IsSuccess ? NoContent() : ErrorResult(result.Error);
    }

    private ActionResult ErrorResult(string error)
    {
        if (MetricAccessErrors.IsNotFound(error))
            return NotFound();

        if (MetricAccessErrors.IsForbidden(error))
            return Problem(detail: error, statusCode: StatusCodes.Status403Forbidden);

        if (MetricAccessErrors.IsConflict(error))
            return Problem(detail: error, statusCode: StatusCodes.Status409Conflict);

        return BadRequest(ProblemDetailsExtensions.ForBadRequest(error, HttpContext));
    }
}
