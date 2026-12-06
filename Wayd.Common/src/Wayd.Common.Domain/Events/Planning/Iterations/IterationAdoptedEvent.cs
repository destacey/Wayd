using System.Text.Json.Serialization;
using NodaTime;
using Wayd.Common.Domain.Enums.AppIntegrations;

namespace Wayd.Common.Domain.Events.Planning.Iterations;

/// <summary>
/// A sync adopted an iteration that Wayd owned, so its details come from the sync's system again. It keeps its id
/// and key.
/// </summary>
public sealed record IterationAdoptedEvent : DomainEvent<IterationAdoptedEvent>, IDomainEventDescriptor, IAggregateEvent
{
    public static ActivityCategory ActivityCategory => ActivityCategory.Updated;

    [JsonConstructor]
    public IterationAdoptedEvent(
        Guid id,
        int key,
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
    public int Key { get; }

    /// <summary>The system the iteration was released from, when it kept a reference.</summary>
    public Connector? PreviousConnector { get; }

    /// <summary>The instance of that system, when known.</summary>
    public string? PreviousSystemId { get; }

    /// <summary>The iteration's identifier in that system, when it kept a reference.</summary>
    public string? PreviousExternalId { get; }

    /// <summary>The kind of outside system that writes the iteration now.</summary>
    public Connector Connector { get; }

    /// <summary>The instance of that system, when known.</summary>
    public string? SystemId { get; }

    /// <summary>The iteration's identifier in that system.</summary>
    public string ExternalId { get; }

    [JsonIgnore]
    public string AggregateType => "Iteration";
    [JsonIgnore]
    public Guid AggregateId => Id;
}
