using JasperFx.Core;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.Models;
using Wayd.Infrastructure.Messaging;
using Wayd.Web.Api.Extensions;
using Wayd.Web.Api.Models.Admin.Messaging;
using Wolverine.Persistence.Durability;
using Wolverine.Persistence.Durability.DeadLetterManagement;

namespace Wayd.Web.Api.Controllers.Admin;

/// <summary>
/// Operational visibility into the Wolverine durable message store (outbox/inbox counts and the
/// dead letter queue). Injects <see cref="IMessageStore"/> directly rather than dispatching through the
/// Wolverine handler pipeline: it is host-plumbing introspection, like <see cref="BackgroundJobsController"/>
/// over Hangfire.
/// </summary>
[Route("api/admin/messaging")]
[ApiController]
public class MessagingController(IMessageStore messageStore, ICurrentPrincipal currentPrincipal) : ControllerBase
{
    private const string HiddenContentDocs =
        "A message about an intake request or a roadmap can name a private one, so its exception message and body are returned only while the caller has admin access on for that area, and never to a token. Otherwise both are null and `hiddenArea` names the area.";

    private readonly IMessageStore _messageStore = messageStore;
    private readonly ICurrentPrincipal _currentPrincipal = currentPrincipal;

    [HttpGet("counts")]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.Messaging)]
    [EndpointSummary("Get counts of persisted message envelopes by lifecycle state.")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<MessagingCountsResponse>> GetCounts()
    {
        var counts = await _messageStore.Admin.FetchCountsAsync();
        return Ok(new MessagingCountsResponse
        {
            Incoming = counts.Incoming,
            Scheduled = counts.Scheduled,
            Outgoing = counts.Outgoing,
            Handled = counts.Handled,
            DeadLetter = counts.DeadLetter,
        });
    }

    [HttpGet("dead-letters")]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.Messaging)]
    [EndpointSummary("Get a page of dead-lettered messages, optionally filtered by message type, exception type, and time range.")]
    [EndpointDescription(HiddenContentDocs)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(HttpValidationProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<PagedResponse<DeadLetterMessageResponse>>> GetDeadLetters(
        CancellationToken cancellationToken,
        [FromQuery] string? messageType = null,
        [FromQuery] string? exceptionType = null,
        [FromQuery] DateTimeOffset? from = null,
        [FromQuery] DateTimeOffset? to = null,
        [FromQuery] int page = PageRequest.FirstPage,
        [FromQuery] int pageSize = PageSizes.Default)
    {
        var paging = new PageRequest(page, pageSize);
        if (!paging.IsValid(ModelState))
        {
            return UnprocessableEntity(ProblemDetailsExtensions.ForValidationErrors(ModelState, HttpContext));
        }

        // Wolverine counts pages from 1 and orders by execution time, oldest first.
        var query = new DeadLetterEnvelopeQuery(new TimeRange(from, to))
        {
            MessageType = messageType,
            ExceptionType = exceptionType,
            PageNumber = paging.Page,
            PageSize = paging.PageSize,
        };

        var results = await _messageStore.DeadLetters.QueryAsync(query, cancellationToken);

        List<DeadLetterMessageResponse> items = [];
        foreach (var envelope in results.Envelopes)
        {
            items.Add(DeadLetterMessageResponse.From(envelope, await HiddenArea(envelope, cancellationToken)));
        }

        return Ok(new PagedResponse<DeadLetterMessageResponse>(
            items, results.TotalCount, paging.Page, paging.PageSize));
    }

    [HttpGet("dead-letters/{id:guid}")]
    [MustHavePermission(ApplicationAction.View, ApplicationResource.Messaging)]
    [EndpointSummary("Get the full detail of a dead-lettered message, including its serialized body.")]
    [EndpointDescription(HiddenContentDocs)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DeadLetterMessageDetailsResponse>> GetDeadLetterById(Guid id, CancellationToken cancellationToken)
    {
        var envelope = await _messageStore.DeadLetters.DeadLetterEnvelopeByIdAsync(id, null);
        if (envelope is null)
        {
            return NotFound();
        }

        var summary = DeadLetterMessageResponse.From(envelope, await HiddenArea(envelope, cancellationToken));
        return Ok(DeadLetterMessageDetailsResponse.From(envelope, summary));
    }

    /// <summary>The area whose private records the message can name and the caller may not read, or null.</summary>
    private async Task<ElevationArea?> HiddenArea(DeadLetterEnvelope envelope, CancellationToken cancellationToken) =>
        StoredMessageContent.AreaOf(envelope.MessageType, envelope.Envelope.Data) is { } area
        && !(ApplicationPermissions.PermissionFor(area) is { } permission && await _currentPrincipal.HoldsPermission(permission, cancellationToken))
            ? area
            : null;

    [HttpPost("dead-letters/replay")]
    [MustHavePermission(ApplicationAction.Run, ApplicationResource.Messaging)]
    [EndpointSummary("Mark dead-lettered messages as replayable. The durability agent moves them back to the incoming queue on its next pass, so replay is asynchronous.")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ReplayDeadLetters([FromBody] DeadLetterMessagesRequest request, CancellationToken cancellationToken)
    {
        // is null: the property initializer doesn't survive an explicit {"ids": null} payload.
        if (request.Ids is null || request.Ids.Count == 0)
        {
            return BadRequest(ProblemDetailsExtensions.ForBadRequest("At least one dead letter message id is required.", HttpContext));
        }

        await _messageStore.DeadLetters.ReplayAsync(new DeadLetterEnvelopeQuery([.. request.Ids]), cancellationToken);
        return Accepted();
    }

    [HttpPost("dead-letters/discard")]
    [MustHavePermission(ApplicationAction.Delete, ApplicationResource.Messaging)]
    [EndpointSummary("Permanently delete dead-lettered messages.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> DiscardDeadLetters([FromBody] DeadLetterMessagesRequest request, CancellationToken cancellationToken)
    {
        // is null: the property initializer doesn't survive an explicit {"ids": null} payload.
        if (request.Ids is null || request.Ids.Count == 0)
        {
            return BadRequest(ProblemDetailsExtensions.ForBadRequest("At least one dead letter message id is required.", HttpContext));
        }

        await _messageStore.DeadLetters.DiscardAsync(new DeadLetterEnvelopeQuery([.. request.Ids]), cancellationToken);
        return NoContent();
    }
}
