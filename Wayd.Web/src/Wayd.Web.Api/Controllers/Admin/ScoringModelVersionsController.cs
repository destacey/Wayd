using CSharpFunctionalExtensions;
using Wayd.Common.Application.Scoring.ScoringModels;
using Wayd.Common.Application.Scoring.ScoringModels.Commands;
using Wayd.Common.Application.Scoring.ScoringModels.Dtos;
using Wayd.Common.Application.Scoring.ScoringModels.Queries;
using Wayd.Web.Api.Extensions;
using Wayd.Web.Api.Models.Admin.ScoringModels;

namespace Wayd.Web.Api.Controllers.Admin;

/// <summary>
/// One version of a scoring model, by the version's id: its definition and, while it is a draft, the edits to it.
/// The model itself — its name, description, lifecycle and list of versions — is under <c>api/scoring-models</c>.
/// </summary>
[Route("api/scoring-model-versions")]
[ApiController]
[McpTools(McpToolset.Ppm, "wayd-ppm")]
public class ScoringModelVersionsController(IDispatcher dispatcher) : ControllerBase
{
    private readonly IDispatcher _dispatcher = dispatcher;

    [HttpGet("{id}")]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.ScoringModels)]
    [EndpointSummary("Get one version of a scoring model with its criteria, rating scales and output formulas.")]
    [EndpointDescription("Any version: the draft, the current one, or a superseded one, which is what a score taken before the model's current version was scored on. Takes the version's UUID, from ScoringModels_GetScoringModelVersions; the model's identity, name and state come with it. Criteria and outputs read as on ScoringModels_GetScoringModel.")]
    [McpTool("ScoringModels_GetScoringModelVersion", "Get scoring model version")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ScoringModelDetailsDto>> GetVersion(Guid id, CancellationToken cancellationToken)
    {
        var version = await _dispatcher.Send(new GetScoringModelVersionQuery(id), cancellationToken);

        return version is not null
            ? Ok(version)
            : NotFound();
    }

    [HttpPut("{id}")]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.ScoringModels)]
    [EndpointSummary("Change a draft scoring model version's change note.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult> UpdateVersion(Guid id, [FromBody] ScoringModelVersionRequest request, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(request.ToUpdateCommand(id), cancellationToken);

        return result.IsSuccess
            ? NoContent()
            : ErrorFor(result);
    }

    [HttpDelete("{id}")]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.ScoringModels)]
    [EndpointSummary("Delete a draft scoring model version.")]
    [EndpointDescription("A model whose only version is its draft is deleted as a whole instead.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult> DeleteVersion(Guid id, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(new DeleteScoringModelVersionCommand(id), cancellationToken);

        return result.IsSuccess
            ? NoContent()
            : ErrorFor(result);
    }

    [HttpPost("{id}/activate")]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.ScoringModels)]
    [EndpointSummary("Activate a draft scoring model version, making it the model's current version.")]
    [EndpointDescription("The version it replaces is superseded in the same change: scores taken with that version keep it, and no longer rank with scores taken with this one until they are scored again. Refused on an archived model. Another change to the model saved meanwhile answers 409.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult> Activate(Guid id, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(new ActivateScoringModelCommand(id), cancellationToken);

        return result.IsSuccess
            ? NoContent()
            : ErrorFor(result);
    }

    [HttpPost("{id}/evaluate")]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.ScoringModels)]
    [ReadOnlyOperation]
    [EndpointSummary("Evaluate (test) a scoring model version against supplied criterion values.")]
    [ProducesResponseType(typeof(ScoringModelEvaluationDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<ScoringModelEvaluationDto>> Evaluate(Guid id, [FromBody] EvaluateScoringModelRequest request, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(request.ToQuery(id), cancellationToken);

        return result.IsSuccess
            ? Ok(result.Value)
            : ErrorFor(result);
    }

    #region Criteria

    [HttpPost("{id}/criteria")]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.ScoringModels)]
    [EndpointSummary("Add a criterion to a proposed scoring model version.")]
    [ProducesResponseType(typeof(Guid), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<Guid>> AddCriterion(Guid id, [FromBody] ScoringModelCriterionRequest request, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(request.ToAddCommand(id), cancellationToken);

        return result.IsSuccess
            ? Created((string?)null, result.Value)
            : ErrorFor(result);
    }

    [HttpPut("{id}/criteria/{criterionId}")]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.ScoringModels)]
    [EndpointSummary("Update a criterion in a proposed scoring model version.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult> UpdateCriterion(Guid id, Guid criterionId, [FromBody] ScoringModelCriterionRequest request, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(request.ToUpdateCommand(id, criterionId), cancellationToken);

        return result.IsSuccess
            ? NoContent()
            : ErrorFor(result);
    }

    [HttpDelete("{id}/criteria/{criterionId}")]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.ScoringModels)]
    [EndpointSummary("Remove a criterion from a proposed scoring model version.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult> RemoveCriterion(Guid id, Guid criterionId, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(new RemoveScoringModelCriterionCommand(id, criterionId), cancellationToken);

        return result.IsSuccess
            ? NoContent()
            : ErrorFor(result);
    }

    [HttpPost("{id}/criteria/reorder")]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.ScoringModels)]
    [EndpointSummary("Reorder criteria in a proposed scoring model version.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult> ReorderCriteria(Guid id, [FromBody] ReorderScoringModelCriteriaRequest request, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(request.ToReorderScoringModelCriteriaCommand(id), cancellationToken);

        return result.IsSuccess
            ? NoContent()
            : ErrorFor(result);
    }

    #endregion Criteria

    #region Scales

    [HttpPost("{id}/scales")]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.ScoringModels)]
    [EndpointSummary("Add a rating scale to a proposed scoring model version.")]
    [ProducesResponseType(typeof(Guid), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<Guid>> AddScale(Guid id, [FromBody] ScoringScaleRequest request, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(request.ToAddCommand(id), cancellationToken);

        return result.IsSuccess
            ? Created((string?)null, result.Value)
            : ErrorFor(result);
    }

    [HttpPut("{id}/scales/{scaleId}")]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.ScoringModels)]
    [EndpointSummary("Rename a rating scale in a proposed scoring model version.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult> UpdateScale(Guid id, Guid scaleId, [FromBody] ScoringScaleRequest request, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(request.ToUpdateCommand(id, scaleId), cancellationToken);

        return result.IsSuccess
            ? NoContent()
            : ErrorFor(result);
    }

    [HttpDelete("{id}/scales/{scaleId}")]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.ScoringModels)]
    [EndpointSummary("Remove a rating scale from a proposed scoring model version.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult> RemoveScale(Guid id, Guid scaleId, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(new RemoveScoringScaleCommand(id, scaleId), cancellationToken);

        return result.IsSuccess
            ? NoContent()
            : ErrorFor(result);
    }

    [HttpPost("{id}/scales/reorder")]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.ScoringModels)]
    [EndpointSummary("Reorder rating scales in a proposed scoring model version.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult> ReorderScales(Guid id, [FromBody] ReorderScoringScalesRequest request, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(request.ToReorderScoringScalesCommand(id), cancellationToken);

        return result.IsSuccess
            ? NoContent()
            : ErrorFor(result);
    }

    #endregion Scales

    #region Scale Levels

    [HttpPost("{id}/scales/{scaleId}/levels")]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.ScoringModels)]
    [EndpointSummary("Add a rating level to a scale.")]
    [ProducesResponseType(typeof(Guid), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<Guid>> AddScaleLevel(Guid id, Guid scaleId, [FromBody] ScoringScaleLevelRequest request, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(request.ToAddCommand(id, scaleId), cancellationToken);

        return result.IsSuccess
            ? Created((string?)null, result.Value)
            : ErrorFor(result);
    }

    [HttpPut("{id}/scales/{scaleId}/levels/{levelId}")]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.ScoringModels)]
    [EndpointSummary("Update a rating level on a scale.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult> UpdateScaleLevel(Guid id, Guid scaleId, Guid levelId, [FromBody] ScoringScaleLevelRequest request, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(request.ToUpdateCommand(id, scaleId, levelId), cancellationToken);

        return result.IsSuccess
            ? NoContent()
            : ErrorFor(result);
    }

    [HttpDelete("{id}/scales/{scaleId}/levels/{levelId}")]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.ScoringModels)]
    [EndpointSummary("Remove a rating level from a scale.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult> RemoveScaleLevel(Guid id, Guid scaleId, Guid levelId, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(new RemoveScoringScaleLevelCommand(id, scaleId, levelId), cancellationToken);

        return result.IsSuccess
            ? NoContent()
            : ErrorFor(result);
    }

    [HttpPost("{id}/scales/{scaleId}/levels/reorder")]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.ScoringModels)]
    [EndpointSummary("Reorder rating levels on a scale.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult> ReorderScaleLevels(Guid id, Guid scaleId, [FromBody] ReorderScoringScaleLevelsRequest request, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(request.ToReorderScoringScaleLevelsCommand(id, scaleId), cancellationToken);

        return result.IsSuccess
            ? NoContent()
            : ErrorFor(result);
    }

    #endregion Scale Levels

    #region Outputs

    [HttpPost("{id}/outputs")]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.ScoringModels)]
    [EndpointSummary("Add an output formula to a proposed scoring model version.")]
    [ProducesResponseType(typeof(Guid), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<Guid>> AddOutput(Guid id, [FromBody] ScoringModelOutputRequest request, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(request.ToAddCommand(id), cancellationToken);

        return result.IsSuccess
            ? Created((string?)null, result.Value)
            : ErrorFor(result);
    }

    [HttpPut("{id}/outputs/{outputId}")]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.ScoringModels)]
    [EndpointSummary("Update an output formula in a proposed scoring model version.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult> UpdateOutput(Guid id, Guid outputId, [FromBody] ScoringModelOutputRequest request, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(request.ToUpdateCommand(id, outputId), cancellationToken);

        return result.IsSuccess
            ? NoContent()
            : ErrorFor(result);
    }

    [HttpDelete("{id}/outputs/{outputId}")]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.ScoringModels)]
    [EndpointSummary("Remove an output formula from a proposed scoring model version.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult> RemoveOutput(Guid id, Guid outputId, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(new RemoveScoringModelOutputCommand(id, outputId), cancellationToken);

        return result.IsSuccess
            ? NoContent()
            : ErrorFor(result);
    }

    [HttpPost("{id}/outputs/reorder")]
    [MustHavePermission(ApplicationAction.Update, ApplicationResource.ScoringModels)]
    [EndpointSummary("Reorder output formulas in a proposed scoring model version.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult> ReorderOutputs(Guid id, [FromBody] ReorderScoringModelOutputsRequest request, CancellationToken cancellationToken)
    {
        var result = await _dispatcher.Send(request.ToReorderScoringModelOutputsCommand(id), cancellationToken);

        return result.IsSuccess
            ? NoContent()
            : ErrorFor(result);
    }

    #endregion Outputs

    private ActionResult ErrorFor(Result result) =>
        ScoringModelSaves.IsConflict(result.Error)
            ? Conflict(ProblemDetailsExtensions.ForConflict(result.Error, HttpContext))
            : BadRequest(result.ToBadRequestObject(HttpContext));

    private ActionResult ErrorFor<T>(Result<T> result) => ErrorFor((Result)result);
}
