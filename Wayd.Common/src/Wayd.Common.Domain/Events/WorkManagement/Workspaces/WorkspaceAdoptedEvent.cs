using System.Text.Json.Serialization;
using NodaTime;
using Wayd.Common.Domain.Enums.AppIntegrations;

namespace Wayd.Common.Domain.Events.WorkManagement.Workspaces;

/// <summary>
/// A connection adopted a workspace that Wayd owned, so its sync writes the workspace again. It keeps its id, key and
/// work items.
/// </summary>
public sealed record WorkspaceAdoptedEvent : DomainEvent<WorkspaceAdoptedEvent>, IDomainEventDescriptor, IAggregateEvent
{
    public static ActivityCategory ActivityCategory => ActivityCategory.Updated;

    [JsonConstructor]
    public WorkspaceAdoptedEvent(
        Guid id,
        string key,
        Connector? previousConnector,
        string? previousSystemId,
        string? previousExternalId,
        Connector connector,
        string? systemId,
        string externalId,
        EventActor actor,
        Instant timestamp)
        : base(actor, "1.0")
    {
        Id = id;
        Key = key;
        PreviousConnector = previousConnector;
        PreviousSystemId = previousSystemId;
        PreviousExternalId = previousExternalId;
        Connector = connector;
        SystemId = systemId;
        ExternalId = externalId;

        Timestamp = timestamp;
    }

    public Guid Id { get; }
    public string Key { get; }

    /// <summary>The system the workspace was released from, when it kept a reference.</summary>
    public Connector? PreviousConnector { get; }

    /// <summary>The instance of that system, when known.</summary>
    public string? PreviousSystemId { get; }

    /// <summary>The workspace's identifier in that system, when it kept a reference.</summary>
    public string? PreviousExternalId { get; }

    /// <summary>The kind of outside system that writes the workspace now.</summary>
    public Connector Connector { get; }

    /// <summary>The instance of that system, when known.</summary>
    public string? SystemId { get; }

    /// <summary>The workspace's identifier in that system.</summary>
    public string ExternalId { get; }

    [JsonIgnore]
    public string AggregateType => "Workspace";
    [JsonIgnore]
    public Guid AggregateId => Id;
}
