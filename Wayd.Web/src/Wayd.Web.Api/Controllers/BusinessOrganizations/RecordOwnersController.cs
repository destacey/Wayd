using Microsoft.AspNetCore.Authorization;
using Microsoft.FeatureManagement.Mvc;
using Wayd.Common.Application.BusinessOrganizations;
using Wayd.Common.Application.BusinessOrganizations.Ownership;
using Wayd.Common.Application.BusinessOrganizations.Ownership.Dtos;
using Wayd.Common.Application.BusinessOrganizations.Ownership.Queries;
using Wayd.Common.Domain.FeatureManagement;
using Wayd.Web.Api.Extensions;
using Wayd.Web.Api.Models.BusinessOrganizations;

namespace Wayd.Web.Api.Controllers.BusinessOrganizations;

/// <summary>
/// The business organization accountable for a record — a team or a team of teams, and every kind of record that
/// registers an ownership subject type — over time.
/// </summary>
/// <remarks>
/// Needs only a signed-in account: every action asks the record's own subject type what the caller may read and change.
/// A record the caller cannot read is 404, never 403.
/// </remarks>
[Route("api/record-owners/{subjectType}/{subjectId:guid}")]
[ApiController]
[Authorize]
[FeatureGate(FeatureFlags.Names.BusinessOrganizations)]
[McpTools(McpToolset.Organization, "wayd-business-organizations")]
public class RecordOwnersController(IDispatcher dispatcher) : ControllerBase
{
    private const string SubjectDocs =
        "`subjectType` names the kind of record — `organization.team` for a team or a team of teams — and `subjectId` is the record's id; a `subjectType` that cannot be owned returns 400. Returns 404 when the record does not exist or you cannot read it.";

    private const string AssignDocs =
        "Needs `Permissions.BusinessOrganizations.View`, and either permission to update the record (for a team, `Permissions.Teams.Update`) or `Permissions.BusinessOrganizations.Manage`; returns 403 otherwise. Returns 409 when someone else changed ownership or the tree at the same moment.";

    private readonly IDispatcher _dispatcher = dispatcher;

    [HttpGet]
    [EndpointSummary("Get which business organization owns a record.")]
    [EndpointDescription(
        $"{SubjectDocs} `asAt` is a `YYYY-MM-DD` day, past or future; omit it for today. Returns the `owner` that day and the record it is `setOn`: this record, the one above it that it inherits from, or null when nobody set one and the top of the tree is the owner. `isInherited` is true when the record has a parent that day, when its owner can only be set at the top of its hierarchy. `periods` are the owners set on this record itself, each with the `id` that correcting it takes, and count only on days it has no parent.")]
    [McpTool("RecordOwners_Get", "Get a record's owning business organization")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RecordOwnerDetailsDto>> Get(string subjectType, Guid subjectId, [FromQuery] LocalDate? asAt, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(new GetRecordOwnerDetailsQuery(subjectType, subjectId, asAt), cancellationToken);

        if (result.IsFailure)
            return BadRequest(result.ToBadRequestObject(HttpContext));

        return result.Value is not null ? Ok(result.Value) : NotFound();
    }

    [HttpPost("change")]
    [EndpointSummary("Give a record another owning business organization from a day.")]
    [EndpointDescription(
        $"{SubjectDocs} For a real change, past or planned: the period covering `effectiveOn` closes the day before and a new one opens, so history keeps the old owner. Everything beneath the record inherits the new one. To fix an owner or a date that was recorded wrongly, use RecordOwners_CorrectPeriod. Refused when the record has a parent on `effectiveOn` (set the owner on the top of its hierarchy instead), when a period already starts that day, and when the organization is not in the tree for the whole time; for one with an end, give `lastDay`. {AssignDocs}")]
    [McpTool("RecordOwners_Change", "Change a record's owning business organization")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult> Change(string subjectType, Guid subjectId, [FromBody] ChangeRecordOwnerRequest request, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(request.ToChangeRecordOwnerCommand(subjectType, subjectId), cancellationToken);

        return result.IsSuccess ? NoContent() : ErrorResult(result.Error);
    }

    [HttpPut("periods/{periodId:guid}")]
    [EndpointSummary("Rewrite an owner period that was recorded wrongly.")]
    [EndpointDescription(
        $"{SubjectDocs} Replaces the period's owner and start, as though it had been entered right; history no longer shows the mistake, though the activity does. The period before it is lengthened or shortened to meet the new `start`. A period given the owner of the one before becomes part of it, which is how a change that will not happen is taken back. For a real change of owner use RecordOwners_Change. `periodId` comes from `periods` on RecordOwners_Get. {AssignDocs}")]
    [McpTool("RecordOwners_CorrectPeriod", "Correct a record's owner period")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult> CorrectPeriod(
        string subjectType, Guid subjectId, Guid periodId, [FromBody] CorrectRecordOwnerPeriodRequest request, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(request.ToCorrectRecordOwnerPeriodCommand(subjectType, subjectId, periodId), cancellationToken);

        return result.IsSuccess ? NoContent() : ErrorResult(result.Error);
    }

    private ActionResult ErrorResult(string error)
    {
        if (RecordOwnershipErrors.IsNotFound(error))
            return Problem(detail: error, statusCode: StatusCodes.Status404NotFound);

        if (RecordOwnershipErrors.IsForbidden(error))
            return Problem(detail: error, statusCode: StatusCodes.Status403Forbidden);

        if (BusinessOrganizationErrors.IsConflict(error))
            return Problem(detail: error, statusCode: StatusCodes.Status409Conflict);

        return BadRequest(ProblemDetailsExtensions.ForBadRequest(error, HttpContext));
    }
}
