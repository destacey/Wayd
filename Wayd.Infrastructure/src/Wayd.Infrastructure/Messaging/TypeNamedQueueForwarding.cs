using Wayd.Common.Domain.Events.Discussions;
using Wayd.Common.Domain.Events.Organization;
using Wayd.Common.Domain.Events.ProjectPortfolioManagement;
using Wolverine;
using Wolverine.Runtime;
using Wolverine.Runtime.Handlers;

namespace Wayd.Infrastructure.Messaging;

/// <summary>
/// Keeps the local queue named for each durable event with several handlers listening, and publishes whatever
/// arrives there again to the queues its handlers listen on.
/// </summary>
/// <remarks>
/// <para>
/// A durable event with one handler is delivered on a local queue named for the event type. Once it has several,
/// each handler has a queue of its own (<c>MultipleHandlerBehavior.Separated</c>) and nothing handles the event
/// on the type's queue. An envelope stored for that queue — still in the inbox when the change was deployed, or a
/// dead letter replayed afterwards — would fail there with <see cref="NoHandlerForEndpointException"/> and
/// dead-letter again on every replay. Wolverine raises that before any failure policy applies, so the only way
/// to deliver it is a handler bound to that queue alone.
/// </para>
/// <para>
/// The handler publishes through the message's own context, so the new envelopes are sent before the old one is
/// completed: a crash in between delivers the event twice rather than never, and durable handlers are idempotent.
/// </para>
/// <para>
/// This is a standing rule, not a one-off migration: an event that gains a second handler later leaves its
/// type's queue at that deploy, the same way. <see cref="EventTypes"/> must list exactly the durable events with
/// several handlers; the Wolverine configuration tests compare it with the handler graph. A type with one handler
/// must never be listed: this handler would replace that handler on its own queue.
/// </para>
/// </remarks>
public static class TypeNamedQueueForwarding
{
    /// <summary>The durable event types with more than one handler.</summary>
    public static readonly IReadOnlyList<Type> EventTypes =
    [
        typeof(DiscussionMessagePostedEvent),
        typeof(TeamCreatedEvent),
        typeof(TeamActivatedEvent),
        typeof(TeamDetailsUpdatedEvent),
        typeof(TeamDeactivatedEvent),
        typeof(ProjectCreatedEvent),
        typeof(ProjectDeletedEvent),
        typeof(ProjectDetailsUpdatedEvent),
        typeof(ProjectKeyChangedEventV2),
        typeof(ProjectStatusChangedEventV2),
#pragma warning disable CS0618
        typeof(TeamUpdatedEvent),
#pragma warning restore CS0618
    ];

    /// <summary>The local queue a durable event with one handler is delivered on: its type's full name.</summary>
    public static string QueueNameFor(Type eventType) => eventType.FullName!.ToLowerInvariant();

    /// <summary>Binds the forwarding handler to the queue named for each of <see cref="EventTypes"/>.</summary>
    public static void Apply(WolverineOptions opts)
    {
        foreach (var eventType in EventTypes)
        {
            opts.LocalQueue(QueueNameFor(eventType)).AddStickyHandler(eventType, new ForwardToHandlerQueues(eventType));
        }
    }

    /// <summary>Publishes the received event again, with its headers, so routing sends it to each handler's queue.</summary>
    private sealed class ForwardToHandlerQueues(Type messageType) : MessageHandler
    {
        public override Type MessageType => messageType;

        public override async Task HandleAsync(MessageContext context, CancellationToken cancellation)
        {
            var envelope = context.Envelope!;
            var options = new DeliveryOptions();
            foreach (var (key, value) in envelope.Headers)
            {
                options.Headers[key] = value;
            }

            await context.PublishAsync(envelope.Message!, options);
        }
    }
}
