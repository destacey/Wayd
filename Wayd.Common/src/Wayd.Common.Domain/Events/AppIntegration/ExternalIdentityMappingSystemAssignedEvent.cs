using System.Text.Json.Serialization;
using Wayd.Common.Domain.Enums.AppIntegrations;
using NodaTime;

namespace Wayd.Common.Domain.Events.AppIntegration;

/// <summary>
/// A mapping recorded before mappings were keyed by outside system was keyed by the system its connection reaches, so
/// every connection to that system shares it.
/// </summary>
/// <remarks>
/// The previous system is always none: a mapping is keyed once and never moves to another system.
/// </remarks>
public sealed record ExternalIdentityMappingSystemAssignedEvent : DomainEvent<ExternalIdentityMappingSystemAssignedEvent>, IDomainEventDescriptor, IAggregateEvent
{
    public static ActivityCategory ActivityCategory => ActivityCategory.Updated;

    [JsonConstructor]
    public ExternalIdentityMappingSystemAssignedEvent(Guid id, Connector connector, string systemId, EventActor actor, Instant timestamp)
        : base(actor, "1.0")
    {
        Id = id;
        Connector = connector;
        SystemId = systemId;

        Timestamp = timestamp;
    }

    public Guid Id { get; }

    /// <summary>The kind of outside system.</summary>
    public Connector Connector { get; }

    /// <summary>The outside system's own id, such as the Azure DevOps organization id.</summary>
    public string SystemId { get; }

    [JsonIgnore]
    public string AggregateType => "ExternalIdentityMapping";
    [JsonIgnore]
    public Guid AggregateId => Id;
}
