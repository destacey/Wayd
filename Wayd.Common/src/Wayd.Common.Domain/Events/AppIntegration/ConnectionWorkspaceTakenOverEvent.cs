using System.Text.Json.Serialization;
using NodaTime;

namespace Wayd.Common.Domain.Events.AppIntegration;

/// <summary>
/// A connection took over a Wayd workspace that earlier connections to the same outside system had synced. The
/// workspace keeps its id, key, work items and history watermark, so the taking connection's next sync carries on
/// from where the previous one stopped. Every previous holder gave the workspace up in the same save.
/// </summary>
/// <remarks>Also listed on each previous holder's Activity, a deleted one included.</remarks>
public sealed record ConnectionWorkspaceTakenOverEvent : DomainEvent<ConnectionWorkspaceTakenOverEvent>, IDomainEventDescriptor, IRelatedAggregateEvent
{
    public static ActivityCategory ActivityCategory => ActivityCategory.Updated;

    [JsonConstructor]
    public ConnectionWorkspaceTakenOverEvent(Guid id, Guid workspaceId, string workspaceKey, Guid workspaceExternalId, IReadOnlyList<Guid> fromConnectionIds, EventActor actor, Instant timestamp)
        : base(actor, "1.0")
    {
        Id = id;
        WorkspaceId = workspaceId;
        WorkspaceKey = workspaceKey;
        WorkspaceExternalId = workspaceExternalId;
        FromConnectionIds = fromConnectionIds;

        Timestamp = timestamp;
    }

    /// <summary>The connection that took the workspace over.</summary>
    public Guid Id { get; }

    /// <summary>The Wayd workspace taken over.</summary>
    public Guid WorkspaceId { get; }

    /// <summary>The Wayd workspace's key, which the take over keeps.</summary>
    public string WorkspaceKey { get; }

    /// <summary>The project's id in the outside system.</summary>
    public Guid WorkspaceExternalId { get; }

    /// <summary>
    /// The connections that held the workspace before, deleted ones included. Empty when none did, as for a
    /// workspace whose connection's record no longer names it.
    /// </summary>
    public IReadOnlyList<Guid> FromConnectionIds { get; }

    [JsonIgnore]
    public string AggregateType => "Connection";
    [JsonIgnore]
    public Guid AggregateId => Id;

    [JsonIgnore]
    public IReadOnlyCollection<AggregateReference> RelatedAggregates => [.. FromConnectionIds.Select(c => new AggregateReference(AggregateType, c))];
}
