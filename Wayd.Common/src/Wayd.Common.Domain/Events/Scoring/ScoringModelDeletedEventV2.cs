using System.Text.Json.Serialization;
using NodaTime;

namespace Wayd.Common.Domain.Events.Scoring;

/// <summary>
/// A proposed scoring model version was deleted.
/// </summary>
/// <remarks>
/// Replaced <see cref="ScoringModelDeletedEvent"/> when a scoring model's name moved to its family. The family and
/// version number are carried because the version is gone by the time anyone reads the entry.
/// </remarks>
public sealed record ScoringModelDeletedEventV2 : DomainEvent<ScoringModelDeletedEventV2>, IDomainEventDescriptor, IAggregateEvent
{
    public static ActivityCategory ActivityCategory => ActivityCategory.Removed;

    [JsonConstructor]
    public ScoringModelDeletedEventV2(
        Guid id,
        int key,
        Guid familyId,
        int version,
        EventActor actor,
        Instant timestamp)
        : base(actor, "2.0")
    {
        Id = id;
        Key = key;
        FamilyId = familyId;
        Version = version;

        Timestamp = timestamp;
    }

    public Guid Id { get; }
    public int Key { get; }

    /// <summary>The family the version belonged to.</summary>
    public Guid FamilyId { get; }

    /// <summary>The version's number within its family.</summary>
    public int Version { get; }

    [JsonIgnore]
    public string AggregateType => "ScoringModel";
    [JsonIgnore]
    public Guid AggregateId => Id;
}
