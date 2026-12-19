using System.Text.Json.Serialization;
using NodaTime;

namespace Wayd.Common.Domain.Events.Scoring;

/// <summary>
/// The change note of a proposed scoring model version was changed, set or cleared.
/// </summary>
public sealed record ScoringModelChangeNoteUpdatedEvent : DomainEvent<ScoringModelChangeNoteUpdatedEvent>, IDomainEventDescriptor, IAggregateEvent
{
    public static ActivityCategory ActivityCategory => ActivityCategory.Updated;

    [JsonConstructor]
    public ScoringModelChangeNoteUpdatedEvent(Guid id, int key, string? changeNote, string? previousChangeNote, EventActor actor, Instant timestamp)
        : base(actor, "1.0")
    {
        Id = id;
        Key = key;
        ChangeNote = changeNote;
        PreviousChangeNote = previousChangeNote;

        Timestamp = timestamp;
    }

    public Guid Id { get; }
    public int Key { get; }

    /// <summary>The change note now; null when it was cleared.</summary>
    public string? ChangeNote { get; }

    /// <summary>The change note before; null when there was none.</summary>
    public string? PreviousChangeNote { get; }

    [JsonIgnore]
    public string AggregateType => "ScoringModel";
    [JsonIgnore]
    public Guid AggregateId => Id;
}
