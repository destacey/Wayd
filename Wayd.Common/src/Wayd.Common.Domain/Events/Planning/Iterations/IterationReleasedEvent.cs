using System.Text.Json.Serialization;
using NodaTime;
using Wayd.Common.Domain.Enums.AppIntegrations;

namespace Wayd.Common.Domain.Events.Planning.Iterations;

/// <summary>
/// An iteration was released from its sync with its workspace, so Wayd's users write it now. It keeps its external
/// reference, so a later sync of the same project can adopt it again.
/// </summary>
public sealed record IterationReleasedEvent : DomainEvent<IterationReleasedEvent>, IDomainEventDescriptor, IAggregateEvent
{
    public static ActivityCategory ActivityCategory => ActivityCategory.Updated;

    [JsonConstructor]
    public IterationReleasedEvent(Guid id, int key, Connector connector, string? systemId, string externalId, EventActor actor, Instant timestamp)
        : base(actor, "1.0")
    {
        Id = id;
        Key = key;
        Connector = connector;
        SystemId = systemId;
        ExternalId = externalId;

        Timestamp = timestamp;
    }

    public Guid Id { get; }
    public int Key { get; }

    /// <summary>The kind of outside system the iteration was released from.</summary>
    public Connector Connector { get; }

    /// <summary>The instance of that system, when known.</summary>
    public string? SystemId { get; }

    /// <summary>The iteration's identifier in that system, which it keeps so a later sync can adopt it.</summary>
    public string ExternalId { get; }

    [JsonIgnore]
    public string AggregateType => "Iteration";
    [JsonIgnore]
    public Guid AggregateId => Id;
}
