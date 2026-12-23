using Wayd.Common.Domain.ModuleManagement;
using CSharpFunctionalExtensions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.FeatureManagement.Mvc;
using Wayd.Common.Domain.FeatureManagement;
using Wayd.DemandManagement.Application.IntakeRequestTagCategories;
using Wayd.DemandManagement.Application.IntakeRequestTagCategories.Commands;
using Wayd.DemandManagement.Application.IntakeRequestTagCategories.Dtos;
using Wayd.DemandManagement.Application.IntakeRequestTagCategories.Queries;
using Wayd.DemandManagement.Domain.Models;
using Wayd.Web.Api.Extensions;
using Wayd.Web.Api.Models.DemandManagement.IntakeRequestTagCategories;

namespace Wayd.Web.Api.Controllers.DemandManagement;

/// <summary>
/// The tag categories reviewers group intake requests by, and the tags on each, managed by the Demand Management
/// Admin.
/// </summary>
/// <remarks>
/// Tags are managed through their category rather than as a resource of their own, because uniqueness within a
/// category is the category's rule to enforce. Applying a tag to a request is on the intake requests endpoints.
/// </remarks>
[Route("api/demand-management/intake-request-tag-categories")]
[ApiController]
[FeatureGate(Modules.Names.DemandManagement)]
[McpTools(McpToolset.Intake, "wayd-intake")]
public class IntakeRequestTagCategoriesController(IDispatcher dispatcher) : ControllerBase
{
    private readonly IDispatcher _dispatcher = dispatcher;

    [HttpGet]
    [McpTool("IntakeRequestTagCategories_GetList", "List intake request tag categories")]
    [Authorize]
    [EndpointSummary("Get the intake request tag categories, each with its tags.")]
    [EndpointDescription("Categories in presentation order, tags alphabetically, inactive tags included. Inactive categories only with `includeInactive`. With `deskId`, only the active categories that desk's agents tag in, which may be none; `includeInactive` is then ignored. Each tag's `requestCount` counts only the requests the caller can see.")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<IntakeRequestTagCategoryDto>>> GetIntakeRequestTagCategories([FromQuery] bool includeInactive = false, [FromQuery] Guid? deskId = null, CancellationToken cancellationToken = default)
    {
        var categories = await _dispatcher.Send(new GetIntakeRequestTagCategoriesQuery(includeInactive, deskId), cancellationToken);
        return Ok(categories);
    }

    [HttpPost]
    [McpTool("IntakeRequestTagCategories_Create", "Create intake request tag category", Destructive = false)]
    [MustHavePermission(ApplicationAction.Administer, ApplicationResource.IntakeRequests)]
    [EndpointSummary("Add an intake request tag category to the end of the list.")]
    [EndpointDescription("The category starts with no tags. `allowsMany` cannot be changed afterwards.")]
    [ApiConventionMethod(typeof(WaydApiConventions), nameof(WaydApiConventions.CreateReturn201Guid))]
    public async Task<ActionResult<Guid>> Create([FromBody] CreateIntakeRequestTagCategoryRequest request, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(request.ToCreateIntakeRequestTagCategoryCommand(), cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetIntakeRequestTagCategories), null, result.Value)
            : BadRequest(result.ToBadRequestObject(HttpContext));
    }

    [HttpPut("{id}")]
    [McpTool("IntakeRequestTagCategories_Update", "Update intake request tag category")]
    [MustHavePermission(ApplicationAction.Administer, ApplicationResource.IntakeRequests)]
    [EndpointSummary("Rename an intake request tag category or change its description.")]
    [EndpointDescription("Refused on a system category.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult> Update(Guid id, [FromBody] UpdateIntakeRequestTagCategoryRequest request, CancellationToken cancellationToken)
    {
        if (id != request.Id)
            return BadRequest(ProblemDetailsExtensions.ForRouteParamMismatch(HttpContext));

        return NoContentOrError(await _dispatcher.Send(request.ToUpdateIntakeRequestTagCategoryCommand(), cancellationToken));
    }

    [HttpPut("{id}/active")]
    [McpTool("IntakeRequestTagCategories_SetActive", "Activate or deactivate intake request tag category")]
    [MustHavePermission(ApplicationAction.Administer, ApplicationResource.IntakeRequests)]
    [EndpointSummary("Take an intake request tag category out of use, or put it back.")]
    [EndpointDescription("Nothing new can be tagged in an inactive category; requests already tagged keep their tags and can still have them removed.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> SetActive(Guid id, [FromBody] SetIntakeRequestTagCategoryActiveRequest request, CancellationToken cancellationToken) =>
        NoContentOrError(await _dispatcher.Send(new SetIntakeRequestTagCategoryActiveCommand(id, request.IsActive), cancellationToken));

    [HttpPut("order")]
    [McpTool("IntakeRequestTagCategories_Reorder", "Reorder intake request tag categories")]
    [MustHavePermission(ApplicationAction.Administer, ApplicationResource.IntakeRequests)]
    [EndpointSummary("Put the intake request tag categories in the order they are presented.")]
    [EndpointDescription("The list must name every category, inactive ones included, exactly once; a partial list is refused.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult> Reorder([FromBody] ReorderIntakeRequestTagCategoriesRequest request, CancellationToken cancellationToken) =>
        NoContentOrError(await _dispatcher.Send(request.ToReorderIntakeRequestTagCategoriesCommand(), cancellationToken));

    [HttpDelete("{id}")]
    [McpTool("IntakeRequestTagCategories_Delete", "Delete intake request tag category")]
    [MustHavePermission(ApplicationAction.Administer, ApplicationResource.IntakeRequests)]
    [EndpointSummary("Delete an intake request tag category and its tags.")]
    [EndpointDescription("Refused on a system category, and while any request is tagged in it; deactivate it instead.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> Delete(Guid id, CancellationToken cancellationToken) =>
        NoContentOrError(await _dispatcher.Send(new DeleteIntakeRequestTagCategoryCommand(id), cancellationToken));

    [HttpPost("{id}/tags")]
    [McpTool("IntakeRequestTagCategories_AddTag", "Add intake request tag", Destructive = false)]
    [MustHavePermission(ApplicationAction.Administer, ApplicationResource.IntakeRequests)]
    [EndpointSummary("Add a tag to an intake request tag category.")]
    [EndpointDescription("Tag names are unique within their category. Refused on a system category.")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<Guid>> AddTag(Guid id, [FromBody] AddIntakeRequestTagRequest request, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(new AddIntakeRequestTagCommand(id, request.Name, request.Description), cancellationToken);

        return result.IsSuccess
            ? Ok(result.Value)
            : ErrorFor(result.Error);
    }

    [HttpPut("{id}/tags/{tagId}")]
    [McpTool("IntakeRequestTagCategories_UpdateTag", "Update intake request tag")]
    [MustHavePermission(ApplicationAction.Administer, ApplicationResource.IntakeRequests)]
    [EndpointSummary("Rename a tag or change its description.")]
    [EndpointDescription("Every request carrying the tag reads the new name. Refused on a system category.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult> UpdateTag(Guid id, Guid tagId, [FromBody] UpdateIntakeRequestTagRequest request, CancellationToken cancellationToken) =>
        NoContentOrError(await _dispatcher.Send(new UpdateIntakeRequestTagCommand(id, tagId, request.Name, request.Description), cancellationToken));

    [HttpPut("{id}/tags/{tagId}/active")]
    [McpTool("IntakeRequestTagCategories_SetTagActive", "Activate or deactivate intake request tag")]
    [MustHavePermission(ApplicationAction.Administer, ApplicationResource.IntakeRequests)]
    [EndpointSummary("Take a tag out of use, or put it back.")]
    [EndpointDescription("An inactive tag cannot be applied; requests already carrying it keep it and can still have it removed. Refused on a system category.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> SetTagActive(Guid id, Guid tagId, [FromBody] SetIntakeRequestTagActiveRequest request, CancellationToken cancellationToken) =>
        NoContentOrError(await _dispatcher.Send(new SetIntakeRequestTagActiveCommand(id, tagId, request.IsActive), cancellationToken));

    [HttpDelete("{id}/tags/{tagId}")]
    [McpTool("IntakeRequestTagCategories_DeleteTag", "Delete intake request tag")]
    [MustHavePermission(ApplicationAction.Administer, ApplicationResource.IntakeRequests)]
    [EndpointSummary("Delete a tag.")]
    [EndpointDescription("Refused on a system category, and while any request carries the tag; deactivate it instead.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> DeleteTag(Guid id, Guid tagId, CancellationToken cancellationToken) =>
        NoContentOrError(await _dispatcher.Send(new DeleteIntakeRequestTagCommand(id, tagId), cancellationToken));

    private ActionResult NoContentOrError(Result result) =>
        result.IsSuccess ? NoContent() : ErrorFor(result.Error);

    private ActionResult ErrorFor(string error) =>
        error is IntakeRequestTagCategoryErrors.NotFoundError or IntakeRequestTagCategory.TagNotFoundError
            ? NotFound()
            : BadRequest(Result.Failure(error).ToBadRequestObject(HttpContext));
}
