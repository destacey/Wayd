using NodaTime;

namespace Wayd.Common.Domain.Events.Scoring;

/// <summary>
/// Tracking began for a scoring model version that existed before <see cref="ScoringModelCreatedEventV2"/> was
/// recorded. Carries that event's payload, describing the version as it stood at <see cref="DomainEvent.Timestamp"/>.
/// </summary>
public sealed record ScoringModelBaselinedEventV2 : BaselineEvent<ScoringModelBaselinedEventV2, ScoringModelCreatedEventV2>
{
    public ScoringModelBaselinedEventV2(Guid id, int key, Guid familyId, int version, Guid? copiedFromId, string? changeNote, ScoringScaleValues[] scales, ScoringCriterionValues[] criteria, ScoringOutputValues[] outputs, Instant? recordCreatedOn, Guid? recordCreatedById, Instant timestamp)
        : base("ScoringModel", id, recordCreatedOn, recordCreatedById, timestamp, "2.0")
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
    }

    public Guid Id { get; }
    public int Key { get; }
    public Guid FamilyId { get; }
    public int Version { get; }
    public Guid? CopiedFromId { get; }
    public string? ChangeNote { get; }
    public ScoringScaleValues[] Scales { get; }
    public ScoringCriterionValues[] Criteria { get; }
    public ScoringOutputValues[] Outputs { get; }
}
