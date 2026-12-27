using Wayd.Common.Domain.Authorization;
using Wolverine.Persistence.Durability;

namespace Wayd.Web.Api.Models.Admin.Messaging;

/// <summary>
/// A single dead-lettered message envelope: what failed, where, and why.
/// </summary>
public class DeadLetterMessageResponse
{
    /// <summary>The message envelope's id; pass it to replay or discard the message.</summary>
    public Guid Id { get; set; }

    /// <summary>The message's type name, identifying which kind of message failed.</summary>
    public string MessageType { get; set; } = default!;

    /// <summary>The listener/queue URI the message was received at (e.g. local://durable/).</summary>
    public string? ReceivedAt { get; set; }

    /// <summary>The service that originally sent the message.</summary>
    public string? Source { get; set; }

    /// <summary>Type of the exception that moved the message to the dead letter queue.</summary>
    public string? ExceptionType { get; set; }

    /// <summary>
    /// Message of the exception that moved the message to the dead letter queue; null when <c>hiddenArea</c> is
    /// set.
    /// </summary>
    public string? ExceptionMessage { get; set; }

    /// <summary>When the message was originally sent.</summary>
    public DateTimeOffset SentAt { get; set; }

    /// <summary>Whether the durability agent is set to move this envelope back to incoming for another attempt.</summary>
    public bool Replayable { get; set; }

    /// <summary>How many times handling the message was attempted before it was dead-lettered.</summary>
    public int Attempts { get; set; }

    /// <summary>
    /// The area to turn on admin access for before the exception message and body are returned, because they can name
    /// a private record; null when nothing is withheld.
    /// </summary>
    public ElevationArea? HiddenArea { get; set; }

    internal static DeadLetterMessageResponse From(DeadLetterEnvelope envelope, ElevationArea? hiddenArea)
    {
        return new DeadLetterMessageResponse
        {
            Id = envelope.Id,
            MessageType = envelope.MessageType,
            ReceivedAt = envelope.ReceivedAt,
            Source = envelope.Source,
            ExceptionType = envelope.ExceptionType,
            ExceptionMessage = hiddenArea is null ? envelope.ExceptionMessage : null,
            SentAt = envelope.SentAt,
            Replayable = envelope.Replayable,
            Attempts = envelope.Envelope.Attempts,
            HiddenArea = hiddenArea,
        };
    }
}
