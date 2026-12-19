using NodaTime;
using Wayd.Common.Domain.Scoring.Enums;

namespace Wayd.Common.Domain.Events.Scoring;

/// <summary>
/// Tracking began for a scoring model family that existed before <see cref="ScoringModelFamilyCreatedEvent"/> was
/// recorded. Carries that event's payload, describing the family as it stood at <see cref="DomainEvent.Timestamp"/>.
/// </summary>
/// <remarks>
/// Every family that predates the event was made from a scoring model that already existed, by the migration
/// that introduced families: that model became its version 1, named by <see cref="FirstVersionId"/>.
/// </remarks>
public sealed record ScoringModelFamilyBaselinedEvent : BaselineEvent<ScoringModelFamilyBaselinedEvent, ScoringModelFamilyCreatedEvent>
{
    public ScoringModelFamilyBaselinedEvent(Guid id, int key, string name, string description, ScoringModelFamilyState state, Guid firstVersionId, Instant? recordCreatedOn, Guid? recordCreatedById, Instant timestamp)
        : base("ScoringModelFamily", id, recordCreatedOn, recordCreatedById, timestamp, "1.0")
    {
        Id = id;
        Key = key;
        Name = name;
        Description = description;
        State = state;
        FirstVersionId = firstVersionId;
    }

    public Guid Id { get; }
    public int Key { get; }
    public string Name { get; }
    public string Description { get; }
    public ScoringModelFamilyState State { get; }
    public Guid FirstVersionId { get; }
}
