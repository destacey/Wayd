using System.Text.Json.Serialization;
using NodaTime;

namespace Wayd.Common.Domain.Events.Scoring;

/// <summary>
/// A version of a scoring model was created as a proposed draft: the first version of a new family, empty or with
/// starting scales, criteria and outputs, or a later version copied from the family's current one.
/// </summary>
/// <remarks>
/// Replaced <see cref="ScoringModelCreatedEvent"/> when a scoring model's name and description moved to its family.
/// Criteria reference their scale by id, so a consumer resolves it from <see cref="Scales"/> in the same payload.
/// </remarks>
public sealed record ScoringModelCreatedEventV2 : DomainEvent<ScoringModelCreatedEventV2>, IDomainEventDescriptor, IAggregateEvent
{
    public static ActivityCategory ActivityCategory => ActivityCategory.Created;

    [JsonConstructor]
    public ScoringModelCreatedEventV2(
        Guid id,
        int key,
        Guid familyId,
        int version,
        Guid? copiedFromId,
        string? changeNote,
        ScoringScaleValues[] scales,
        ScoringCriterionValues[] criteria,
        ScoringOutputValues[] outputs,
        EventActor actor,
        Instant timestamp)
        : base(actor, "2.0")
    {
        Id = id;
        Key = key;
        FamilyId = familyId;
        Version = version;
        CopiedFromId = copiedFromId;
        ChangeNote = changeNote;
        Scales = [.. scales];
        Criteria = [.. criteria];
        Outputs = [.. outputs];

        Timestamp = timestamp;
    }

    public Guid Id { get; }
    public int Key { get; }

    /// <summary>The family the version belongs to.</summary>
    public Guid FamilyId { get; }

    /// <summary>The version's number within its family, from 1.</summary>
    public int Version { get; }

    /// <summary>The version this one was copied from; null for a family's first version.</summary>
    public Guid? CopiedFromId { get; }

    /// <summary>What the version changes, as its author described it; null when none was given.</summary>
    public string? ChangeNote { get; }

    /// <summary>The scales it was created with, in display order.</summary>
    public ScoringScaleValues[] Scales { get; }

    /// <summary>The criteria it was created with, in display order.</summary>
    public ScoringCriterionValues[] Criteria { get; }

    /// <summary>The outputs it was created with, in evaluation order.</summary>
    public ScoringOutputValues[] Outputs { get; }

    [JsonIgnore]
    public string AggregateType => "ScoringModel";
    [JsonIgnore]
    public Guid AggregateId => Id;
}
