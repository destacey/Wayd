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
[Route("api/business-organization-types")]
[ApiController]
[FeatureGate(FeatureFlags.Names.BusinessOrganizations)]
[McpTools(McpToolset.Organization, "wayd-business-organizations")]
public class BusinessOrganizationTypesController(IDispatcher dispatcher) : ControllerBase
{
    private readonly IDispatcher _dispatcher = dispatcher;

    [HttpGet]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.BusinessOrganizations)]
    [EndpointSummary("Get the organization types.")]
    [EndpointDescription(
        "Returns the types in order, such as Division and Department, each with how many business organizations have it. Inactive ones are left out unless `includeInactive` is true. A type describes an organization; it does not decide how deep it sits.")]
    [McpTool("BusinessOrganizationTypes_GetList", "List business organization types")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<BusinessOrganizationTypeDto>>> GetList([FromQuery] bool includeInactive = false, CancellationToken cancellationToken = default)
    {
        return Ok(await _dispatcher.Send(new GetBusinessOrganizationTypesQuery(includeInactive), cancellationToken));
    }

    [HttpPost]
    [MustHavePermission(ApplicationAction.Manage, ApplicationResource.BusinessOrganizations)]
    [EndpointSummary("Create an organization type.")]
    [EndpointDescription(
        "Adds an active type, last in the list, and returns its id. Names are unique, ignoring case.")]
    [McpTool("BusinessOrganizationTypes_Create", "Create business organization type", Destructive = false)]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<Guid>> Create([FromBody] BusinessOrganizationTypeRequest request, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(new CreateBusinessOrganizationTypeCommand(request.Name, request.Description), cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetList), null, result.Value)
            : ErrorResult(result.Error);
    }

    [HttpPut("{id:guid}")]
    [MustHavePermission(ApplicationAction.Manage, ApplicationResource.BusinessOrganizations)]
    [EndpointSummary("Change an organization type's name and description.")]
    [EndpointDescription(
        "Sets both from the request, so an omitted `description` is cleared. Every organization with the type shows the new name.")]
    [McpTool("BusinessOrganizationTypes_Update", "Update business organization type")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult> Update(Guid id, [FromBody] BusinessOrganizationTypeRequest request, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(new UpdateBusinessOrganizationTypeCommand(id, request.Name, request.Description), cancellationToken);

        return result.IsSuccess ? NoContent() : ErrorResult(result.Error);
    }

    [HttpPost("{id:guid}/activate")]
    [MustHavePermission(ApplicationAction.Manage, ApplicationResource.BusinessOrganizations)]
    [EndpointSummary("Offer an organization type again.")]
    [EndpointDescription(
        "Refused when it is already active.")]
    [McpTool("BusinessOrganizationTypes_Activate", "Activate business organization type")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult> Activate(Guid id, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(new SetBusinessOrganizationTypeActiveCommand(id, IsActive: true), cancellationToken);

        return result.IsSuccess ? NoContent() : ErrorResult(result.Error);
    }

    [HttpPost("{id:guid}/deactivate")]
    [MustHavePermission(ApplicationAction.Manage, ApplicationResource.BusinessOrganizations)]
    [EndpointSummary("Stop offering an organization type.")]
    [EndpointDescription(
        "Organizations that have it keep it. Refused when it is already inactive.")]
    [McpTool("BusinessOrganizationTypes_Deactivate", "Deactivate business organization type")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult> Deactivate(Guid id, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(new SetBusinessOrganizationTypeActiveCommand(id, IsActive: false), cancellationToken);

        return result.IsSuccess ? NoContent() : ErrorResult(result.Error);
    }

    [HttpDelete("{id:guid}")]
    [MustHavePermission(ApplicationAction.Manage, ApplicationResource.BusinessOrganizations)]
    [EndpointSummary("Delete an organization type no business organization has.")]
    [EndpointDescription(
        "Refused while any organization has it, ended ones included: deactivate it instead.")]
    [McpTool("BusinessOrganizationTypes_Delete", "Delete business organization type")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(new DeleteBusinessOrganizationTypeCommand(id), cancellationToken);

        return result.IsSuccess ? NoContent() : ErrorResult(result.Error);
    }

    [HttpPut("order")]
    [MustHavePermission(ApplicationAction.Manage, ApplicationResource.BusinessOrganizations)]
    [EndpointSummary("Put the organization types in a new order.")]
    [EndpointDescription(
        "`typeIds` lists every type, active and inactive, each once.")]
    [McpTool("BusinessOrganizationTypes_Reorder", "Reorder business organization types")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult> Reorder([FromBody] ReorderBusinessOrganizationTypesRequest request, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(new ReorderBusinessOrganizationTypesCommand(request.TypeIds), cancellationToken);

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
