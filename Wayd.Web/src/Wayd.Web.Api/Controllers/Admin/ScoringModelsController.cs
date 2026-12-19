using Wayd.Common.Application.Activities.Dtos;
using CSharpFunctionalExtensions;
using Wayd.Common.Application.Models;
using Wayd.Common.Application.Scoring.ScoringModels;
using Wayd.Common.Application.Scoring.ScoringModels.Commands;
using Wayd.Common.Application.Scoring.ScoringModels.Dtos;
using Wayd.Common.Application.Scoring.ScoringModels.Queries;
using Wayd.Common.Domain.Scoring.Enums;
using Wayd.Web.Api.Extensions;
using Wayd.Web.Api.Models.Admin.ScoringModels;

namespace Wayd.Web.Api.Controllers.Admin;

[Route("api/scoring-models")]
[ApiController]
[McpTools(McpToolset.Ppm, "wayd-ppm")]
public class ScoringModelsController(ILogger<ScoringModelsController> logger, IDispatcher dispatcher) : ControllerBase
{
    private readonly ILogger<ScoringModelsController> _logger = logger;
    private readonly IDispatcher _dispatcher = dispatcher;

    [HttpGet]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.ScoringModels)]
    [EndpointSummary("Get a list of scoring models — the formula-driven models portfolios score and rank their projects with.")]
    [EndpointDescription(
        "Each carries its UUID `id`, numeric `key`, name, description, state (Proposed, Active, Archived), the `version` it is shown by — its current version, or its draft until one is activated — with that version's `versionId`, and how many criteria, scales and outputs the version has. Filter with `state`; only an Active model can be assigned to a portfolio, so pass `Active` to find the UUID that Portfolios_AssignScoringModel takes. A portfolio's current model is on Portfolios_GetPortfolio, and a project's on Projects_GetScoringContext.")]
    [McpTool("ScoringModels_GetScoringModels", "List scoring models")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IEnumerable<ScoringModelListDto>>> GetScoringModels([FromQuery] ScoringModelState? state, CancellationToken cancellationToken)
    {
        var models = await _dispatcher.Send(new GetScoringModelsQuery(state), cancellationToken);

        return Ok(models);
    }

    [HttpGet("{idOrKey}")]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.ScoringModels)]
    [EndpointSummary("Get a scoring model with its criteria, rating scales and output formulas.")]
    [EndpointDescription(
        "Criteria are what a project is rated on: one with a `scaleId` is rated by choosing a level of that scale, any other takes a number. Outputs are named formulas over the criteria's `token`s, and the one with `isPrimary` is the headline score; the formulas alone decide the score, so a criterion's `weight` is informational only. The criteria, scales and outputs are those of the model's current version, or of its draft until one is activated; `versionId` identifies that version and `version` numbers it; ScoringModels_GetScoringModelVersions lists the model's other versions. Accepts the model's UUID or numeric key.")]
    [McpTool("ScoringModels_GetScoringModel", "Get scoring model")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ScoringModelDetailsDto>> GetScoringModel(string idOrKey, CancellationToken cancellationToken)
    {
        var model = await _dispatcher.Send(new GetScoringModelQuery(idOrKey), cancellationToken);

        return model is not null
            ? Ok(model)
            : NotFound();
    }

    [HttpGet("{idOrKey}/activities")]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.ScoringModels)]
    [EndpointSummary("Get activity history for the scoring model.")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<PagedResponse<ActivityLogDto>>> GetActivities(string idOrKey, [FromQuery] int page = PageRequest.FirstPage, [FromQuery] int pageSize = PageSizes.Default, CancellationToken cancellationToken = default)
    {
        var result = await _dispatcher.Send(new GetScoringModelActivitiesQuery(new IdOrKey(idOrKey), new PageRequest(page, pageSize)), cancellationToken);

        return result.Value is not null
            ? Ok(result.Value)
            : NotFound();
    }

    [HttpPost]
    [MustHavePermission(ApplicationAction.Create, ApplicationResource.ScoringModels)]
    [EndpointSummary("Create a scoring model.")]
    [ApiConventionMethod(typeof(WaydApiConventions), nameof(WaydApiConventions.CreateReturn201Guid))]
    public async Task<ActionResult<Guid>> Create([FromBody] CreateScoringModelRequest request, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(request.ToCreateScoringModelCommand(), cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetScoringModel), new { idOrKey = result.Value }, result.Value)
            : ErrorFor(result);
    }

    [HttpPut("{id}")]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.ScoringModels)]
    [EndpointSummary("Update a scoring model.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult> Update(Guid id, [FromBody] UpdateScoringModelRequest request, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(request.ToUpdateScoringModelCommand(id), cancellationToken);

        return result.IsSuccess
            ? NoContent()
            : ErrorFor(result);
    }

    [HttpDelete("{id}")]
    [MustHavePermission(ApplicationAction.Delete, ApplicationResource.ScoringModels)]
    [EndpointSummary("Delete a scoring model.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(new DeleteScoringModelCommand(id), cancellationToken);

        return result.IsSuccess
            ? NoContent()
            : ErrorFor(result);
    }

    [HttpPost("{id}/archive")]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.ScoringModels)]
    [EndpointSummary("Archive a scoring model.")]
    [EndpointDescription("Stops it being assigned; portfolios and desks already using it keep scoring with its current version. Refused while it has a draft version, which could never be activated afterwards.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult> Archive(Guid id, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(new ArchiveScoringModelCommand(id), cancellationToken);

        return result.IsSuccess
            ? NoContent()
            : ErrorFor(result);
    }

    [HttpGet("{idOrKey}/versions")]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.ScoringModels)]
    [EndpointSummary("Get a scoring model's versions, newest first.")]
    [EndpointDescription("Each version is a full definition of the model. One is Active, the current version new scores are taken with; at most one is Proposed, a draft being revised; the rest are Superseded, kept so the scores taken with them show what they were scored on. A score records the version it was taken with (`scoringModelVersion` on a project or intake request score). Read a version's criteria and outputs with ScoringModels_GetScoringModelVersion. Accepts the model's UUID or numeric key.")]
    [McpTool("ScoringModels_GetScoringModelVersions", "List scoring model versions")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IEnumerable<ScoringModelVersionListDto>>> GetVersions(string idOrKey, CancellationToken cancellationToken)
    {
        var versions = await _dispatcher.Send(new GetScoringModelVersionsQuery(new IdOrKey(idOrKey)), cancellationToken);

        return versions is not null
            ? Ok(versions)
            : NotFound();
    }

    [HttpPost("{id}/versions")]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.ScoringModels)]
    [EndpointSummary("Create the next version of a scoring model as a draft copied from its current version.")]
    [EndpointDescription("Returns the new version's id, which the version endpoints take. Refused on an archived model, on one with no active version yet, and while it already has a draft. Another change to the model saved meanwhile answers 409.")]
    [ProducesResponseType(typeof(Guid), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<Guid>> CreateVersion(Guid id, [FromBody] ScoringModelVersionRequest request, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(request.ToCreateCommand(id), cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(ScoringModelVersionsController.GetVersion), "ScoringModelVersions", new { id = result.Value }, result.Value)
            : ErrorFor(result);
    }

    private ActionResult ErrorFor(Result result) =>
        ScoringModelSaves.IsConflict(result.Error)
            ? Conflict(ProblemDetailsExtensions.ForConflict(result.Error, HttpContext))
            : BadRequest(result.ToBadRequestObject(HttpContext));

    private ActionResult ErrorFor<T>(Result<T> result) => ErrorFor((Result)result);
}
