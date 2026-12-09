using System.Text.Json.Serialization;
using NodaTime;
using Wayd.Common.Domain.Interfaces.ProductManagement;

namespace Wayd.Common.Domain.Events.ProductManagement;

/// <summary>
/// A product node's name, description or external identifier changed.
/// </summary>
/// <remarks>
/// One type for all three, because no consumer handles a rename differently from a reworded description;
/// split an event only when some consumer would react differently.
/// <para>
/// Scoped rather than a generic "product updated": it names which facet changed and carries the new values,
/// instead of telling a subscriber only to re-read the record. Changes a consumer <em>does</em> react
/// differently to — reparenting, retyping, a lifecycle move — have their own types.
/// </para>
/// </remarks>
public sealed record ProductDetailsUpdatedEvent : DomainEvent<ProductDetailsUpdatedEvent>, IDomainEventDescriptor, IProductManagementEvent, ISimpleProduct
{
    public static ActivityCategory ActivityCategory => ActivityCategory.Updated;

    public ProductDetailsUpdatedEvent(Guid id, int key, string name, string? description, string? externalId, EventActor actor, Instant timestamp)
        : base(actor, "1.0")
    {
        Id = id;
        Key = key;
        Name = name;
        Description = description;
        ExternalId = externalId;

        Timestamp = timestamp;
    }

    public Guid Id { get; }
    public int Key { get; }
    public string Name { get; }
    public string? Description { get; }
    public string? ExternalId { get; }

    [JsonIgnore]
    public string AggregateType => "Product";
    [JsonIgnore]
    public Guid AggregateId => Id;
}
