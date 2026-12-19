using System.Text.Json.Serialization;
using NodaTime;

namespace Wayd.Common.Domain.Events.Scoring;

/// <summary>
/// A scoring model family's name or description was edited.
/// </summary>
public sealed record ScoringModelFamilyDetailsUpdatedEvent : DomainEvent<ScoringModelFamilyDetailsUpdatedEvent>, IDomainEventDescriptor, IAggregateEvent
{
    public static ActivityCategory ActivityCategory => ActivityCategory.Updated;

    [JsonConstructor]
    public ScoringModelFamilyDetailsUpdatedEvent(
        Guid id,
        int key,
        string name,
        string description,
        ScoringModelFamilyDetails previous,
        EventActor actor,
        Instant timestamp)
        : base(actor, "1.0")
    {
        Id = id;
        Key = key;
        Name = name;
        Description = description;
        Previous = previous;

        Timestamp = timestamp;
    }

    public Guid Id { get; }
    public int Key { get; }
    public string Name { get; }
    public string Description { get; }

    /// <summary>The details this edit replaced.</summary>
    public ScoringModelFamilyDetails Previous { get; }

    [JsonIgnore]
    public string AggregateType => "ScoringModelFamily";
    [JsonIgnore]
    public Guid AggregateId => Id;
}
