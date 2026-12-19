using System.Text.Json.Serialization;
using NodaTime;

namespace Wayd.Common.Domain.Events.Scoring;

/// <summary>
/// A scoring model's active version was superseded by a later version of the same model, and is now read-only.
/// </summary>
/// <remarks>
/// Only the active version can be superseded, so the type records both ends of the transition. Scores taken with it
/// keep pointing at it, and no longer rank with scores taken with its replacement until they are scored again.
/// </remarks>
public sealed record ScoringModelSupersededEvent : DomainEvent<ScoringModelSupersededEvent>, IDomainEventDescriptor, IAggregateEvent
{
    public static ActivityCategory ActivityCategory => ActivityCategory.StateChanged;

    [JsonConstructor]
    public ScoringModelSupersededEvent(Guid id, int key, Guid supersededById, EventActor actor, Instant timestamp)
        : base(actor, "1.0")
    {
        Id = id;
        Key = key;
        SupersededById = supersededById;

        Timestamp = timestamp;
    }

    public Guid Id { get; }
    public int Key { get; }

    /// <summary>The version activated in its place.</summary>
    public Guid SupersededById { get; }

    [JsonIgnore]
    public string AggregateType => "ScoringModel";
    [JsonIgnore]
    public Guid AggregateId => Id;
}
