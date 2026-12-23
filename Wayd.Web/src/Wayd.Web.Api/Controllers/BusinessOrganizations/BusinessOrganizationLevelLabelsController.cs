using Microsoft.FeatureManagement.Mvc;
using Wayd.Common.Application.BusinessOrganizations;
using Wayd.Common.Application.BusinessOrganizations.Commands;
using Wayd.Common.Application.BusinessOrganizations.Dtos;
using Wayd.Common.Application.BusinessOrganizations.Queries;
using Wayd.Common.Domain.FeatureManagement;
using Wayd.Web.Api.Extensions;
using Wayd.Web.Api.Models.BusinessOrganizations;

namespace Wayd.Web.Api.Controllers.BusinessOrganizations;

/// <summary>The names an admin gives the levels of the business organization tree.</summary>
[Route("api/business-organization-level-labels")]
[ApiController]
[FeatureGate(FeatureFlags.Names.BusinessOrganizations)]
[McpTools(McpToolset.Organization, "wayd-business-organizations")]
public class BusinessOrganizationLevelLabelsController(IDispatcher dispatcher) : ControllerBase
{
    private readonly IDispatcher _dispatcher = dispatcher;

    [HttpGet]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.BusinessOrganizations)]
    [EndpointSummary("Get the level labels.")]
    [EndpointDescription(
        "Returns the labels in order, such as Division and Department, each with how many business organizations have it. Inactive ones are left out unless `includeInactive` is true. A label describes an organization; it does not decide how deep it sits.")]
    [McpTool("BusinessOrganizationLevelLabels_GetList", "List business organization level labels")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<BusinessOrganizationLevelLabelDto>>> GetList([FromQuery] bool includeInactive = false, CancellationToken cancellationToken = default)
    {
        return Ok(await _dispatcher.Send(new GetBusinessOrganizationLevelLabelsQuery(includeInactive), cancellationToken));
    }

    [HttpPost]
    [MustHavePermission(ApplicationAction.Manage, ApplicationResource.BusinessOrganizations)]
    [EndpointSummary("Create a level label.")]
    [EndpointDescription(
        "Adds an active label, last in the list, and returns its id. Names are unique, ignoring case.")]
    [McpTool("BusinessOrganizationLevelLabels_Create", "Create business organization level label", Destructive = false)]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<Guid>> Create([FromBody] BusinessOrganizationLevelLabelRequest request, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(new CreateBusinessOrganizationLevelLabelCommand(request.Name, request.Description), cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetList), null, result.Value)
            : ErrorResult(result.Error);
    }

    [HttpPut("{id:guid}")]
    [MustHavePermission(ApplicationAction.Manage, ApplicationResource.BusinessOrganizations)]
    [EndpointSummary("Change a level label's name and description.")]
    [EndpointDescription(
        "Sets both from the request, so an omitted `description` is cleared. Every organization with the label shows the new name.")]
    [McpTool("BusinessOrganizationLevelLabels_Update", "Update business organization level label")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult> Update(Guid id, [FromBody] BusinessOrganizationLevelLabelRequest request, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(new UpdateBusinessOrganizationLevelLabelCommand(id, request.Name, request.Description), cancellationToken);

        return result.IsSuccess ? NoContent() : ErrorResult(result.Error);
    }

    [HttpPost("{id:guid}/activate")]
    [MustHavePermission(ApplicationAction.Manage, ApplicationResource.BusinessOrganizations)]
    [EndpointSummary("Offer a level label again.")]
    [EndpointDescription(
        "Refused when it is already active.")]
    [McpTool("BusinessOrganizationLevelLabels_Activate", "Activate business organization level label")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult> Activate(Guid id, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(new SetBusinessOrganizationLevelLabelActiveCommand(id, IsActive: true), cancellationToken);

        return result.IsSuccess ? NoContent() : ErrorResult(result.Error);
    }

    [HttpPost("{id:guid}/deactivate")]
    [MustHavePermission(ApplicationAction.Manage, ApplicationResource.BusinessOrganizations)]
    [EndpointSummary("Stop offering a level label.")]
    [EndpointDescription(
        "Organizations that have it keep it. Refused when it is already inactive.")]
    [McpTool("BusinessOrganizationLevelLabels_Deactivate", "Deactivate business organization level label")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult> Deactivate(Guid id, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(new SetBusinessOrganizationLevelLabelActiveCommand(id, IsActive: false), cancellationToken);

        return result.IsSuccess ? NoContent() : ErrorResult(result.Error);
    }

    [HttpDelete("{id:guid}")]
    [MustHavePermission(ApplicationAction.Manage, ApplicationResource.BusinessOrganizations)]
    [EndpointSummary("Delete a level label no business organization has.")]
    [EndpointDescription(
        "Refused while any organization has it, ended ones included: deactivate it instead.")]
    [McpTool("BusinessOrganizationLevelLabels_Delete", "Delete business organization level label")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(new DeleteBusinessOrganizationLevelLabelCommand(id), cancellationToken);

        return result.IsSuccess ? NoContent() : ErrorResult(result.Error);
    }

    [HttpPut("order")]
    [MustHavePermission(ApplicationAction.Manage, ApplicationResource.BusinessOrganizations)]
    [EndpointSummary("Put the level labels in a new order.")]
    [EndpointDescription(
        "`labelIds` lists every label, active and inactive, each once.")]
    [McpTool("BusinessOrganizationLevelLabels_Reorder", "Reorder business organization level labels")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult> Reorder([FromBody] ReorderBusinessOrganizationLevelLabelsRequest request, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(new ReorderBusinessOrganizationLevelLabelsCommand(request.LabelIds), cancellationToken);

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
