using System.Text.Json.Serialization;
using NodaTime;
using Wayd.Common.Domain.Scoring.Enums;

namespace Wayd.Common.Domain.Events.Scoring;

/// <summary>
/// A scoring model family was created, together with its first version as a proposed draft.
/// </summary>
/// <remarks>
/// The first version records its own creation in <see cref="ScoringModelCreatedEventV2"/>.
/// </remarks>
public sealed record ScoringModelFamilyCreatedEvent : DomainEvent<ScoringModelFamilyCreatedEvent>, IDomainEventDescriptor, IAggregateEvent
{
    public static ActivityCategory ActivityCategory => ActivityCategory.Created;

    [JsonConstructor]
    public ScoringModelFamilyCreatedEvent(
        Guid id,
        int key,
        string name,
        string description,
        ScoringModelFamilyState state,
        Guid firstVersionId,
        EventActor actor,
        Instant timestamp)
        : base(actor, "1.0")
    {
        Id = id;
        Key = key;
        Name = name;
        Description = description;
        State = state;
        FirstVersionId = firstVersionId;

        Timestamp = timestamp;
    }

    public Guid Id { get; }
    public int Key { get; }
    public string Name { get; }
    public string Description { get; }

    /// <summary>The family's lifecycle state.</summary>
    public ScoringModelFamilyState State { get; }

    /// <summary>The family's version 1.</summary>
    public Guid FirstVersionId { get; }

    [JsonIgnore]
    public string AggregateType => "ScoringModelFamily";
    [JsonIgnore]
    public Guid AggregateId => Id;
}
