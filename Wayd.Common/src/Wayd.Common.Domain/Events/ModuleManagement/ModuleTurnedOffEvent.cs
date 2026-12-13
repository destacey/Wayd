using System.Text.Json.Serialization;
using NodaTime;

namespace Wayd.Common.Domain.Events.ModuleManagement;

/// <summary>
/// An administrator turned a module off. Its data is kept.
/// </summary>
public sealed record ModuleTurnedOffEvent : DomainEvent<ModuleTurnedOffEvent>, IDomainEventDescriptor, IAggregateEvent
{
    public static ActivityCategory ActivityCategory => ActivityCategory.StateChanged;

    [JsonConstructor]
    public ModuleTurnedOffEvent(
        Guid id,
        string name,
        EventActor actor,
        Instant timestamp)
        : base(actor, "1.0")
    {
        Id = id;
        Name = name;

        Timestamp = timestamp;
    }

    /// <summary>The module switch's id.</summary>
    public Guid Id { get; }

    /// <summary>The module's key.</summary>
    public string Name { get; }

    [JsonIgnore]
    public string AggregateType => "ModuleSwitch";

    [JsonIgnore]
    public Guid AggregateId => Id;
}
