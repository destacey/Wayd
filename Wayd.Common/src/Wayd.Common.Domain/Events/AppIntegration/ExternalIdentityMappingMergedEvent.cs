using System.Text.Json.Serialization;
using Wayd.Common.Domain.AppIntegrations;
using NodaTime;

namespace Wayd.Common.Domain.Events.AppIntegration;

/// <summary>
/// Two connections to one outside system had each recorded the same person, and this mapping was removed in favour
/// of the other, which now holds the person for every connection to the system.
/// </summary>
/// <remarks>
/// Carries the decision of both mappings, so where two connections' admins decided the same person differently, the
/// decision dropped is on record beside the one kept. Also listed on the kept mapping's Activity.
/// </remarks>
public sealed record ExternalIdentityMappingMergedEvent : DomainEvent<ExternalIdentityMappingMergedEvent>, IDomainEventDescriptor, IRelatedAggregateEvent
{
    public static ActivityCategory ActivityCategory => ActivityCategory.Removed;

    [JsonConstructor]
    public ExternalIdentityMappingMergedEvent(
        Guid id,
        Guid mergedIntoId,
        ExternalIdentityMappingStatus status,
        Guid? employeeId,
        ExternalIdentityMappingStatus keptStatus,
        Guid? keptEmployeeId,
        EventActor actor,
        Instant timestamp)
        : base(actor, "1.0")
    {
        Id = id;
        MergedIntoId = mergedIntoId;
        Status = status;
        EmployeeId = employeeId;
        KeptStatus = keptStatus;
        KeptEmployeeId = keptEmployeeId;

        Timestamp = timestamp;
    }

    /// <summary>The id of the removed mapping.</summary>
    public Guid Id { get; }

    /// <summary>The mapping kept for the person.</summary>
    public Guid MergedIntoId { get; }

    /// <summary>The removed mapping's status when it was removed.</summary>
    public ExternalIdentityMappingStatus Status { get; }

    /// <summary>The employee the removed mapping resolved to, or null when it resolved to none.</summary>
    public Guid? EmployeeId { get; }

    /// <summary>The kept mapping's status, which the merge leaves as it was.</summary>
    public ExternalIdentityMappingStatus KeptStatus { get; }

    /// <summary>The employee the kept mapping resolves to, or null when it resolves to none.</summary>
    public Guid? KeptEmployeeId { get; }

    [JsonIgnore]
    public string AggregateType => "ExternalIdentityMapping";
    [JsonIgnore]
    public Guid AggregateId => Id;

    [JsonIgnore]
    public IReadOnlyCollection<AggregateReference> RelatedAggregates => [new(AggregateType, MergedIntoId)];
}
