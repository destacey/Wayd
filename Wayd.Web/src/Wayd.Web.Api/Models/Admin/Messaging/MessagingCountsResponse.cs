namespace Wayd.Web.Api.Models.Admin.Messaging;

/// <summary>
/// Snapshot of the Wolverine durable message store: how many envelopes are currently persisted in
/// each lifecycle bucket. In a healthy system incoming/outgoing hover near zero — envelopes only
/// linger during backlog, scheduled delivery, or after an unclean shutdown.
/// </summary>
public class MessagingCountsResponse
{
    /// <summary>Received messages persisted and waiting to be handled.</summary>
    public int Incoming { get; set; }

    /// <summary>Messages persisted for delivery at a later time.</summary>
    public int Scheduled { get; set; }

    /// <summary>Messages persisted and waiting to be sent.</summary>
    public int Outgoing { get; set; }

    /// <summary>Handled messages still retained, kept briefly so a duplicate delivery is recognised.</summary>
    public int Handled { get; set; }

    /// <summary>Messages that failed and were moved to the dead letter queue.</summary>
    public int DeadLetter { get; set; }
}
