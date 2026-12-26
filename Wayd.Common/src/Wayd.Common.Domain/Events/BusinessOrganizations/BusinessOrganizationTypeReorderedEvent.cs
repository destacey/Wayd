using System.Text.Json.Serialization;
using NodaTime;

namespace Wayd.Common.Domain.Events.BusinessOrganizations;

/// <summary>
/// A business organization type moved to another position in the list.
/// </summary>
/// <remarks>Raised by each type whose position changed, so reordering the list records one entry per type moved.</remarks>
public sealed record BusinessOrganizationTypeReorderedEvent : DomainEvent<BusinessOrganizationTypeReorderedEvent>, IDomainEventDescriptor, IAggregateEvent
{
    public static ActivityCategory ActivityCategory => ActivityCategory.Updated;

    [JsonConstructor]
    public BusinessOrganizationTypeReorderedEvent(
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

    /// <summary>The type's id.</summary>
    public Guid Id { get; }

    /// <summary>The type's position before the move, lowest first.</summary>
    public int FromOrder { get; }

    /// <summary>The type's position after the move, lowest first.</summary>
    public int ToOrder { get; }

    [JsonIgnore]
    public string AggregateType => "BusinessOrganizationType";

    [JsonIgnore]
    public Guid AggregateId => Id;
}
