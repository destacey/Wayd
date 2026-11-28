using System.Text.Json.Serialization;
using NodaTime;
using Wayd.Common.Domain.Models;
using Wayd.Common.Domain.Enums.AppIntegrations;

namespace Wayd.Common.Domain.Events.AppIntegration;

/// <summary>
/// An outside system was recorded, the first time a connection learned its id.
/// </summary>
public sealed record ExternalSystemCreatedEvent : DomainEvent<ExternalSystemCreatedEvent>, IDomainEventDescriptor, IAggregateEvent
{
    public static ActivityCategory ActivityCategory => ActivityCategory.Created;

    [JsonConstructor]
    public ExternalSystemCreatedEvent(Guid id, Connector connector, string systemId, string name, string? baseUrl, ExternalLinkTemplates? linkTemplates, EventActor actor, Instant timestamp)
        : base(actor, "1.1")
    {
        Id = id;
        Connector = connector;
        SystemId = systemId;
        Name = name;
        BaseUrl = baseUrl;
        LinkTemplates = linkTemplates;

        Timestamp = timestamp;
    }

    public Guid Id { get; }
    public Connector Connector { get; }

    /// <summary>The system's own identifier for itself.</summary>
    public string SystemId { get; }
    public string Name { get; }
    public string? BaseUrl { get; }

    /// <summary>
    /// Where the system shows each kind of record. Null on events raised before systems held templates; the system
    /// raised a details update carrying them afterwards.
    /// </summary>
    public ExternalLinkTemplates? LinkTemplates { get; }

    [JsonIgnore]
    public string AggregateType => "ExternalSystem";
    [JsonIgnore]
    public Guid AggregateId => Id;
}
