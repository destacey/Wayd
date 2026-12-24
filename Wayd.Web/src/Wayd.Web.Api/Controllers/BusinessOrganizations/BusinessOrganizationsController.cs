using Microsoft.FeatureManagement.Mvc;
using Wayd.Common.Application.Activities.Dtos;
using Wayd.Common.Application.BusinessOrganizations;
using Wayd.Common.Application.BusinessOrganizations.Commands;
using Wayd.Common.Application.BusinessOrganizations.Dtos;
using Wayd.Common.Application.BusinessOrganizations.Imports;
using Wayd.Common.Application.BusinessOrganizations.Queries;
using Wayd.Common.Application.Exceptions;
using Wayd.Common.Application.Imports.Commands;
using Wayd.Common.Application.Models;
using Wayd.Common.Domain.FeatureManagement;
using Wayd.Organization.Application.Teams.Dtos;
using Wayd.Organization.Application.Teams.Queries;
using Wayd.Web.Api.Extensions;
using Wayd.Web.Api.Models.BusinessOrganizations;

namespace Wayd.Web.Api.Controllers.BusinessOrganizations;

/// <summary>The company-wide tree of business organizations and each one's dated place in it.</summary>
[Route("api/business-organizations")]
[ApiController]
[FeatureGate(FeatureFlags.Names.BusinessOrganizations)]
[McpTools(McpToolset.Organization, "wayd-business-organizations")]
public class BusinessOrganizationsController(IDispatcher dispatcher, ICsvService csvService) : ControllerBase
{
    private readonly IDispatcher _dispatcher = dispatcher;
    private readonly ICsvService _csvService = csvService;

    [HttpGet]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.BusinessOrganizations)]
    [EndpointSummary("Get the business organizations.")]
    [EndpointDescription(
        "Returns every planned and active business organization by name, as they stand today: `state` (Planned, Active, Ended), today's `parent`, and the first and last days they are in the tree. Ended ones are left out unless `includeEnded` is true. A business organization says which part of the company is accountable; it is not a team or a team of teams. Use BusinessOrganizations_GetTree for the hierarchy.")]
    [McpTool("BusinessOrganizations_GetList", "List business organizations")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<BusinessOrganizationListDto>>> GetList([FromQuery] bool includeEnded = false, CancellationToken cancellationToken = default)
    {
        return Ok(await _dispatcher.Send(new GetBusinessOrganizationsQuery(includeEnded), cancellationToken));
    }

    [HttpGet("tree")]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.BusinessOrganizations)]
    [EndpointSummary("Get the tree of business organizations on a day.")]
    [EndpointDescription(
        "`asAt` is a `YYYY-MM-DD` day, past or future; omit it for today. Returns only the organizations in the tree that day, each parent before its children, with its `parentId` and `level` (the root is 1). Names, codes and labels are today's: only the place in the tree is dated.")]
    [McpTool("BusinessOrganizations_GetTree", "Get business organization tree")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<BusinessOrganizationTreeDto>> GetTree([FromQuery] LocalDate? asAt, CancellationToken cancellationToken)
    {
        return Ok(await _dispatcher.Send(new GetBusinessOrganizationTreeQuery(asAt), cancellationToken));
    }

    [HttpGet("{idOrKey}")]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.BusinessOrganizations)]
    [EndpointSummary("Get one business organization.")]
    [EndpointDescription(
        "Takes the UUID `id` or integer `key`. Returns its details, `state`, `ancestors` and `children` today, and `parentPeriods`: every parent it has had, has and will have. A period's `id` is what correcting it or canceling the move that opened it takes. `canBeDeleted` is false once anything has been, or is planned to be, beneath it, or it has owned a record that still exists; end it instead.")]
    [McpTool("BusinessOrganizations_Get", "Get business organization")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BusinessOrganizationDetailsDto>> Get(string idOrKey, CancellationToken cancellationToken)
    {
        var organization = await _dispatcher.Send(new GetBusinessOrganizationQuery(new IdOrKey(idOrKey)), cancellationToken);

        return organization is not null
            ? Ok(organization)
            : NotFound();
    }

    [HttpGet("{idOrKey}/activities")]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.BusinessOrganizations)]
    [EndpointSummary("Get a business organization's activity history, newest first.")]
    [EndpointDescription(
        "Takes the UUID `id` or integer `key`. Covers its own creation, detail changes, moves, corrections, canceled moves, end and reinstatement. Entries with `isRelated` are another organization's, named in `raisedOn`, that joined, left or changed its days beneath this one, or was deleted from beneath it (`raisedOn` is then null). A future move or end is recorded when it is entered, not on the day it takes effect. Each entry has a `category`, the acting `employee` when there is one, a `timestamp`, a `summary` and a `payload` carrying the values before and after. Paged.")]
    [McpTool("BusinessOrganizations_GetActivities", "Get business organization activity history")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<PagedResponse<ActivityLogDto>>> GetActivities(string idOrKey, [FromQuery] int page = PageRequest.FirstPage, [FromQuery] int pageSize = PageSizes.Default, CancellationToken cancellationToken = default)
    {
        var result = await _dispatcher.Send(new GetBusinessOrganizationActivitiesQuery(new IdOrKey(idOrKey), new PageRequest(page, pageSize)), cancellationToken);

        return result.Value is not null
            ? Ok(result.Value)
            : NotFound();
    }

    [HttpGet("{idOrKey}/teams")]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.BusinessOrganizations)]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.Teams)]
    [EndpointSummary("Get the team graphs a business organization owns today.")]
    [EndpointDescription(
        "Takes the UUID `id` or integer `key`. Returns the top of each graph by name: the teams and teams of teams beneath no other today that it owns, without those whose last active day has passed. Everything beneath them has the same owner. Graphs owned by the organizations beneath this one are not included. The root also owns every graph nobody set an owner for, marked by `isOwnerSet` false.")]
    [McpTool("BusinessOrganizations_GetTeams", "List team graphs a business organization owns")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<List<OwnedTeamDto>>> GetTeams(string idOrKey, CancellationToken cancellationToken)
    {
        var teams = await _dispatcher.Send(new GetOwnedTeamsQuery(new IdOrKey(idOrKey)), cancellationToken);

        return teams is not null
            ? Ok(teams)
            : NotFound();
    }

    [HttpPost]
    [MustHavePermission(ApplicationAction.Manage, ApplicationResource.BusinessOrganizations)]
    [EndpointSummary("Create a business organization.")]
    [EndpointDescription(
        "Places it beneath `parentId` from `startsOn`, which may be past or future; the parent must be in the tree from that day on, with no end. `code` is 2 to 10 letters and digits, unique among business organizations, ended ones included. The tree has at most seven levels counting the root, on every day. Returns the new id and key.")]
    [McpTool("BusinessOrganizations_Create", "Create business organization", Destructive = false)]
    [ProducesResponseType(typeof(ObjectIdAndKey), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<ObjectIdAndKey>> Create([FromBody] CreateBusinessOrganizationRequest request, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(request.ToCreateBusinessOrganizationCommand(), cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(Get), new { idOrKey = result.Value.Id.ToString() }, result.Value)
            : ErrorResult(result.Error);
    }

    [HttpPost("import")]
    [MustHavePermission(ApplicationAction.Manage, ApplicationResource.BusinessOrganizations)]
    [EndpointSummary("Import business organizations, each with its first parent, from a csv file. Returns the run — 200 once it has finished, 202 while it is still queued or running.")]
    [EndpointDescription(
        "Takes one row per business organization to create, in any order. ParentCode names the organization it sits beneath from StartsOn, whether in the file or already in Wayd; blank puts it directly beneath the top of the tree. The file applies as one unit: if any row is rejected, nothing is created.")]
    [ProducesResponseType(typeof(ImportProcessDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ImportProcessDto), StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [CsvImport(BusinessOrganizationImportDefinition.ImportKey)]
    public async Task<ActionResult> Import(
        [FromForm, CsvRows(typeof(ImportBusinessOrganizationRequest))] IFormFile file,
        [FromQuery] Guid? submissionGroupId, [FromQuery] bool validateOnly,
        [FromServices] ImportSubmissionResponder responder,
        CancellationToken cancellationToken)
    {
        try
        {
            List<SubmittedImportRow<ImportBusinessOrganizationDto>> rows = [];
            var validator = new ImportBusinessOrganizationRequestValidator();
            foreach (var organization in _csvService.ReadCsv<ImportBusinessOrganizationRequest>(file.OpenReadStream()))
            {
                var validationResults = await validator.ValidateAsync(organization, cancellationToken);
                if (!validationResults.IsValid)
                {
                    foreach (var error in validationResults.Errors)
                        ModelState.AddModelError(error.PropertyName, $"{error.ErrorMessage} (Business organization: {organization.ImportId ?? organization.Code})");

                    return UnprocessableEntity(ProblemDetailsExtensions.ForValidationErrors(ModelState, HttpContext));
                }

                rows.Add(new SubmittedImportRow<ImportBusinessOrganizationDto>(organization.ImportId, organization.ToImportBusinessOrganizationDto()));
            }

            var result = await _dispatcher.Send(new ImportBusinessOrganizationsCommand(rows, submissionGroupId, validateOnly), cancellationToken);

            return result.IsSuccess
                ? await responder.Respond(this, result.Value, cancellationToken)
                : BadRequest(result.ToBadRequestObject(HttpContext));
        }
        catch (CsvFileException ex)
        {
            return BadRequest(ProblemDetailsExtensions.ForBadRequest(ex.Message, HttpContext));
        }
    }

    [HttpPut("{id:guid}")]
    [MustHavePermission(ApplicationAction.Manage, ApplicationResource.BusinessOrganizations)]
    [EndpointSummary("Change a business organization's name, code, description and level label.")]
    [EndpointDescription(
        "Sets all four from the request, so an omitted `description` or `levelLabelId` is cleared: read the organization first and send back what should stay. Its place in the tree is not changed; use BusinessOrganizations_Move or BusinessOrganizations_CorrectParentPeriod for that. The root can be renamed too.")]
    [McpTool("BusinessOrganizations_Update", "Update business organization")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult> Update(Guid id, [FromBody] UpdateBusinessOrganizationRequest request, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(request.ToUpdateBusinessOrganizationCommand(id), cancellationToken);

        return result.IsSuccess ? NoContent() : ErrorResult(result.Error);
    }

    [HttpPost("{id:guid}/move")]
    [MustHavePermission(ApplicationAction.Manage, ApplicationResource.BusinessOrganizations)]
    [EndpointSummary("Move a business organization beneath another parent from a day.")]
    [EndpointDescription(
        "For a real reorganisation, past or planned: the period covering `effectiveOn` closes the day before and a new one opens beneath `parentId`, so history keeps the old parent. Everything beneath it moves with it. To fix a parent or date that was recorded wrongly, use BusinessOrganizations_CorrectParentPeriod. Refused for the root, and when any day would then have a loop, more than seven levels, or a parent that is not in the tree.")]
    [McpTool("BusinessOrganizations_Move", "Move business organization")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult> Move(Guid id, [FromBody] MoveBusinessOrganizationRequest request, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(new MoveBusinessOrganizationCommand(id, request.ParentId, request.EffectiveOn), cancellationToken);

        return result.IsSuccess ? NoContent() : ErrorResult(result.Error);
    }

    [HttpPut("{id:guid}/parent-periods/{periodId:guid}")]
    [MustHavePermission(ApplicationAction.Manage, ApplicationResource.BusinessOrganizations)]
    [EndpointSummary("Rewrite a parent period that was recorded wrongly.")]
    [EndpointDescription(
        "Replaces the period's parent and start, as though it had been entered right; history no longer shows the mistake, though the activity does. The period before it is lengthened or shortened to meet the new `start`, and a period given its neighbour's parent becomes part of that neighbour. For a real change of parent use BusinessOrganizations_Move. `periodId` comes from `parentPeriods` on BusinessOrganizations_Get.")]
    [McpTool("BusinessOrganizations_CorrectParentPeriod", "Correct business organization parent period")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult> CorrectParentPeriod(Guid id, Guid periodId, [FromBody] CorrectBusinessOrganizationParentPeriodRequest request, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(new CorrectBusinessOrganizationParentPeriodCommand(id, periodId, request.ParentId, request.Start), cancellationToken);

        return result.IsSuccess ? NoContent() : ErrorResult(result.Error);
    }

    [HttpDelete("{id:guid}/parent-periods/{periodId:guid}")]
    [MustHavePermission(ApplicationAction.Manage, ApplicationResource.BusinessOrganizations)]
    [EndpointSummary("Take back a move.")]
    [EndpointDescription(
        "Removes the period the move opened and lets the one before it run on, whether the move is planned or already took effect. When the next move goes back to the same parent, that one is taken back with it. `periodId` is the period the move opened, from `parentPeriods` on BusinessOrganizations_Get. The first period is not a move: correct it instead.")]
    [McpTool("BusinessOrganizations_CancelMove", "Cancel business organization move")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult> CancelMove(Guid id, Guid periodId, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(new CancelBusinessOrganizationMoveCommand(id, periodId), cancellationToken);

        return result.IsSuccess ? NoContent() : ErrorResult(result.Error);
    }

    [HttpPost("{id:guid}/end")]
    [MustHavePermission(ApplicationAction.Manage, ApplicationResource.BusinessOrganizations)]
    [EndpointSummary("End a business organization.")]
    [EndpointDescription(
        "`lastDay` is its last day in the tree, past or future. It keeps its history and its code stays taken. Refused for the root, while another organization is still beneath it after that day (move or end those first), and when a move is planned for later (cancel it first). Refused too while it owns any record, such as a team, after that day, unless `successorId` names the organization that takes every such record from the next day; each record's activity shows the handover. BusinessOrganizations_GetTeams lists the teams it owns today; the refusal can also count inactive teams, teams now beneath another that kept an owner of their own, and teams planned to join it later, which that list leaves out.")]
    [McpTool("BusinessOrganizations_End", "End business organization")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult> End(Guid id, [FromBody] EndBusinessOrganizationRequest request, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(new EndBusinessOrganizationCommand(id, request.LastDay, request.SuccessorId), cancellationToken);

        return result.IsSuccess ? NoContent() : ErrorResult(result.Error);
    }

    [HttpPut("{id:guid}/end")]
    [MustHavePermission(ApplicationAction.Manage, ApplicationResource.BusinessOrganizations)]
    [EndpointSummary("Rewrite a business organization's last day that was recorded wrongly.")]
    [EndpointDescription(
        "For one that has an end, past or planned: replaces its last day with `lastDay`. Refused when it has no end (use BusinessOrganizations_End), when another organization is beneath it after that day, and when its parent is not in the tree until then. An earlier day is refused while it owns records after it, unless `successorId` names the organization that takes them; they can include teams BusinessOrganizations_GetTeams leaves out, as for BusinessOrganizations_End. A later day does not bring back the records it handed over.")]
    [McpTool("BusinessOrganizations_CorrectEnd", "Correct business organization last day")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult> CorrectEnd(Guid id, [FromBody] EndBusinessOrganizationRequest request, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(new CorrectBusinessOrganizationEndCommand(id, request.LastDay, request.SuccessorId), cancellationToken);

        return result.IsSuccess ? NoContent() : ErrorResult(result.Error);
    }

    [HttpPost("{id:guid}/reinstate")]
    [MustHavePermission(ApplicationAction.Manage, ApplicationResource.BusinessOrganizations)]
    [EndpointSummary("Take back a business organization's end.")]
    [EndpointDescription(
        "It stays beneath its last parent as though it had never ended, with no gap. Records a successor took stay with the successor. Refused when it has no end, when that parent has an end, and when any day would then have more than seven levels. To change the last day rather than remove it, use BusinessOrganizations_CorrectEnd.")]
    [McpTool("BusinessOrganizations_Reinstate", "Reinstate business organization")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult> Reinstate(Guid id, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(new ReinstateBusinessOrganizationCommand(id), cancellationToken);

        return result.IsSuccess ? NoContent() : ErrorResult(result.Error);
    }

    [HttpDelete("{id:guid}")]
    [MustHavePermission(ApplicationAction.Manage, ApplicationResource.BusinessOrganizations)]
    [EndpointSummary("Delete a business organization nothing has ever referred to.")]
    [EndpointDescription(
        "For one created by mistake. Refused for the root, for any that has been, or is planned to be, a parent, and for any that has ever owned a record that still exists: use BusinessOrganizations_End for those.")]
    [McpTool("BusinessOrganizations_Delete", "Delete business organization")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(new DeleteBusinessOrganizationCommand(id), cancellationToken);

        return result.IsSuccess ? NoContent() : ErrorResult(result.Error);
    }

    private ActionResult ErrorResult(string error)
    {
        if (BusinessOrganizationErrors.IsNotFound(error))
            return NotFound();

        if (BusinessOrganizationErrors.IsConflict(error))
            return Problem(detail: error, statusCode: StatusCodes.Status409Conflict);

        return BadRequest(ProblemDetailsExtensions.ForBadRequest(error, HttpContext));
    }
}
