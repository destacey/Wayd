using System.Text;
using Wolverine.Persistence.Durability;

namespace Wayd.Web.Api.Models.Admin.Messaging;

/// <summary>
/// Full detail for a single dead-lettered message, including its message body serialized as JSON.
/// </summary>
public class DeadLetterMessageDetailsResponse : DeadLetterMessageResponse
{
    /// <summary>
    /// The message body as UTF-8 text, normally JSON; null when the envelope carries no body or
    /// <c>hiddenArea</c> is set.
    /// </summary>
    public string? Body { get; set; }

    /// <summary>The body's content type, such as <c>application/json</c>.</summary>
    public string? ContentType { get; set; }

    /// <summary>Correlation id shared by the message and the messages and operations that led to it, for tracing.</summary>
    public string? CorrelationId { get; set; }

    /// <summary>URI of the endpoint the message was sent to.</summary>
    public string? Destination { get; set; }

    /// <summary>When the message was scheduled to run, for a scheduled message; null when it was not scheduled.</summary>
    public DateTimeOffset? ExecutionTime { get; set; }

    internal static DeadLetterMessageDetailsResponse From(DeadLetterEnvelope envelope, DeadLetterMessageResponse summary)
    {
        return new DeadLetterMessageDetailsResponse
        {
            Id = summary.Id,
            MessageType = summary.MessageType,
            ReceivedAt = summary.ReceivedAt,
            Source = summary.Source,
            ExceptionType = summary.ExceptionType,
            ExceptionMessage = summary.ExceptionMessage,
            SentAt = summary.SentAt,
            Replayable = summary.Replayable,
            Attempts = summary.Attempts,
            HiddenArea = summary.HiddenArea,
            Body = summary.HiddenArea is null && envelope.Envelope.Data is { Length: > 0 } data ? Encoding.UTF8.GetString(data) : null,
            ContentType = envelope.Envelope.ContentType,
            CorrelationId = envelope.Envelope.CorrelationId,
            Destination = envelope.Envelope.Destination?.ToString(),
            ExecutionTime = envelope.ExecutionTime,
        };
    }
}
