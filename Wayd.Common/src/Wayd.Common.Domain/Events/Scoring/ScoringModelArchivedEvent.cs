using System.Text.Json.Serialization;
using NodaTime;

namespace Wayd.Common.Domain.Events.Scoring;

/// <summary>
/// An active scoring model was archived and can no longer be assigned.
/// </summary>
/// <remarks>
/// Only an active model can be archived, so the type records both ends of the transition. Scores already recorded against it are unaffected.
/// <para>
/// Each model it was raised on became version 1 of a family, and the family took the archiving: that version is
/// Active again, with no entry recording the move. In a version's history this event therefore means its family was
/// archived, never that the version left Active; a reader folding a version's state must not apply it.
/// </para>
/// </remarks>
[Obsolete("Superseded by ScoringModelFamilyArchivedEvent: archiving belongs to a scoring model's family. Kept only to deserialize payloads already written as this type.")]
public sealed record ScoringModelArchivedEvent : DomainEvent<ScoringModelArchivedEvent>, IDomainEventDescriptor, IAggregateEvent
{
    public static ActivityCategory ActivityCategory => ActivityCategory.StateChanged;

    [JsonConstructor]
    public ScoringModelArchivedEvent(Guid id, int key, EventActor actor, Instant timestamp)
        : base(actor, "1.0")
    {
        Id = id;
        Key = key;

        Timestamp = timestamp;
    }

    public Guid Id { get; }
    public int Key { get; }

    [JsonIgnore]
    public string AggregateType => "ScoringModel";
    [JsonIgnore]
    public Guid AggregateId => Id;
}
