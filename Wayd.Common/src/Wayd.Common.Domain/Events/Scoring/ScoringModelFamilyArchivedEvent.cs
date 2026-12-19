using System.Text.Json.Serialization;
using NodaTime;

namespace Wayd.Common.Domain.Events.Scoring;

/// <summary>
/// An active scoring model family was archived and can no longer be assigned.
/// </summary>
/// <remarks>
/// Only an active family can be archived, so the type records both ends of the transition. Portfolios and desks
/// already using it keep scoring with its current version.
/// </remarks>
public sealed record ScoringModelFamilyArchivedEvent : DomainEvent<ScoringModelFamilyArchivedEvent>, IDomainEventDescriptor, IAggregateEvent
{
    public static ActivityCategory ActivityCategory => ActivityCategory.StateChanged;

    [JsonConstructor]
    public ScoringModelFamilyArchivedEvent(Guid id, int key, EventActor actor, Instant timestamp)
        : base(actor, "1.0")
    {
        Id = id;
        Key = key;

        Timestamp = timestamp;
    }

    public Guid Id { get; }
    public int Key { get; }

    [JsonIgnore]
    public string AggregateType => "ScoringModelFamily";
    [JsonIgnore]
    public Guid AggregateId => Id;
}
