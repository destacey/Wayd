using Wayd.Common.Application.Activities.Dtos;
using Wayd.Common.Application.Models;
using Wayd.Common.Application.ModuleManagement.Commands;
using Wayd.Common.Application.ModuleManagement.Dtos;
using Wayd.Common.Application.ModuleManagement.Queries;
using Wayd.Web.Api.Extensions;
using Wayd.Web.Api.Models.Admin;

namespace Wayd.Web.Api.Controllers.Admin;

[Route("api/admin/modules")]
[ApiController]
public class ModulesController(IDispatcher dispatcher) : ControllerBase
{
    private readonly IDispatcher _dispatcher = dispatcher;

    [HttpGet]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.FeatureFlags)]
    [EndpointSummary("Get the modules declared in code, with what each requires and whether it is on.")]
    [EndpointDescription("A module is a part of Wayd turned on or off as a whole. While it is off its endpoints answer 404, its pages, menus, MCP tools and skills are gone, its imports, sync and jobs do not run, and its data is kept.")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<ModuleDto>>> GetModules(CancellationToken cancellationToken)
    {
        var modules = await _dispatcher.Send(new GetModulesQuery(), cancellationToken);
        return Ok(modules);
    }

    [HttpPut("{name}")]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.FeatureFlags)]
    [EndpointSummary("Turn a module on or off.")]
    [EndpointDescription("Refused, naming what is in the way, when turning the module on while a module it requires is off, or off while a module that requires it is on.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult> SetModuleState(string name, [FromBody] SetModuleStateRequest request, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(new SetModuleStateCommand(name, request.IsEnabled), cancellationToken);
        return result.IsSuccess
            ? NoContent()
            : BadRequest(result.ToBadRequestObject(HttpContext));
    }

    [HttpGet("{name}/activities")]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.FeatureFlags)]
    [EndpointSummary("Get when a module was seeded and turned on or off.")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<PagedResponse<ActivityLogDto>>> GetModuleActivities(string name, [FromQuery] int page = PageRequest.FirstPage, [FromQuery] int pageSize = PageSizes.Default, CancellationToken cancellationToken = default)
    {
        var result = await _dispatcher.Send(new GetModuleActivitiesQuery(name, new PageRequest(page, pageSize)), cancellationToken);
        return result.IsSuccess
            ? Ok(result.Value)
            : NotFound(ProblemDetailsExtensions.ForNotFound(result.Error, HttpContext));
    }
}
