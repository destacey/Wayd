using System.Text.Json.Serialization;
using NodaTime;
using Wayd.Common.Domain.Models;

namespace Wayd.Common.Domain.Events.AppIntegration;

/// <summary>
/// An outside system's name, base URL or link templates changed, refreshed from a connection that reaches it.
/// </summary>
public sealed record ExternalSystemDetailsUpdatedEvent : DomainEvent<ExternalSystemDetailsUpdatedEvent>, IDomainEventDescriptor, IAggregateEvent
{
    public static ActivityCategory ActivityCategory => ActivityCategory.Updated;

    [JsonConstructor]
    public ExternalSystemDetailsUpdatedEvent(Guid id, string name, string? baseUrl, ExternalLinkTemplates? linkTemplates, ExternalSystemDetails previous, EventActor actor, Instant timestamp)
        : base(actor, "1.1")
    {
        Id = id;
        Name = name;
        BaseUrl = baseUrl;
        LinkTemplates = linkTemplates;
        Previous = previous;

        Timestamp = timestamp;
    }

    public Guid Id { get; }
    public string Name { get; }
    public string? BaseUrl { get; }

    /// <summary>Where the system shows each kind of record. Null on events raised before systems held templates.</summary>
    public ExternalLinkTemplates? LinkTemplates { get; }

    /// <summary>The details this change replaced.</summary>
    public ExternalSystemDetails Previous { get; }

    [JsonIgnore]
    public string AggregateType => "ExternalSystem";
    [JsonIgnore]
    public Guid AggregateId => Id;
}

/// <summary>
/// An outside system's descriptive details taken together, as <see cref="ExternalSystemDetailsUpdatedEvent.Previous"/>
/// records the values a change replaced.
/// </summary>
/// <param name="Name">The name the system is shown by.</param>
/// <param name="BaseUrl">The address the system is reached at, when it has one.</param>
/// <param name="LinkTemplates">Where the system shows each kind of record. Null on events raised before systems held templates.</param>
public sealed record ExternalSystemDetails(string Name, string? BaseUrl, ExternalLinkTemplates? LinkTemplates = null);
