using System.Text.Json.Serialization;
using NodaTime;

namespace Wayd.Common.Domain.Events.BusinessOrganizations;

/// <summary>
/// A business organization level label moved to another position in the list.
/// </summary>
/// <remarks>Raised by each label whose position changed, so reordering the list records one entry per label moved.</remarks>
public sealed record BusinessOrganizationLevelLabelReorderedEvent : DomainEvent<BusinessOrganizationLevelLabelReorderedEvent>, IDomainEventDescriptor, IAggregateEvent
{
    public static ActivityCategory ActivityCategory => ActivityCategory.Updated;

    [JsonConstructor]
    public BusinessOrganizationLevelLabelReorderedEvent(
        Guid id,
        int fromOrder,
        int toOrder,
        EventActor actor,
        Instant timestamp)
        : base(actor, "1.0")
    {
        Id = id;
        FromOrder = fromOrder;
        ToOrder = toOrder;

        Timestamp = timestamp;
    }

    /// <summary>The label's id.</summary>
    public Guid Id { get; }

    /// <summary>The label's position before the move, lowest first.</summary>
    public int FromOrder { get; }

    /// <summary>The label's position after the move, lowest first.</summary>
    public int ToOrder { get; }

    [JsonIgnore]
    public string AggregateType => "BusinessOrganizationLevelLabel";

    [JsonIgnore]
    public Guid AggregateId => Id;
}
