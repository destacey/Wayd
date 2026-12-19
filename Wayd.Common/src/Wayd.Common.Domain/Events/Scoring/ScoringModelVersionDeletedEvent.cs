using System.Text.Json.Serialization;
using NodaTime;

namespace Wayd.Common.Domain.Events.Scoring;

/// <summary>
/// A draft version of a scoring model was deleted, leaving the model's other versions in place.
/// </summary>
/// <remarks>
/// Raised on the model rather than the version: the model's history reads only the versions it still holds, so
/// without this the draft's whole life, its deletion included, would vanish from it.
/// </remarks>
public sealed record ScoringModelVersionDeletedEvent : DomainEvent<ScoringModelVersionDeletedEvent>, IDomainEventDescriptor, IAggregateEvent
{
    public static ActivityCategory ActivityCategory => ActivityCategory.Removed;

    [JsonConstructor]
    public ScoringModelVersionDeletedEvent(Guid id, int key, Guid versionId, int version, EventActor actor, Instant timestamp)
        : base(actor, "1.0")
    {
        Id = id;
        Key = key;
        VersionId = versionId;
        Version = version;

        Timestamp = timestamp;
    }

    /// <summary>The scoring model the version belonged to.</summary>
    public Guid Id { get; }
    public int Key { get; }

    /// <summary>The deleted version's id.</summary>
    public Guid VersionId { get; }

    /// <summary>The deleted version's number within the model.</summary>
    public int Version { get; }

    [JsonIgnore]
    public string AggregateType => "ScoringModelFamily";
    [JsonIgnore]
    public Guid AggregateId => Id;
}
