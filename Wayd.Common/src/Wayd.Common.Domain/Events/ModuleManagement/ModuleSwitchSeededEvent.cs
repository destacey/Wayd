using System.Text.Json.Serialization;
using NodaTime;

namespace Wayd.Common.Domain.Events.ModuleManagement;

/// <summary>
/// A module's switch was first stored: off on a new instance, or, on an instance that predates the module, in the
/// state its former flag held or its data called for.
/// </summary>
public sealed record ModuleSwitchSeededEvent : DomainEvent<ModuleSwitchSeededEvent>, IDomainEventDescriptor, IAggregateEvent
{
    public static ActivityCategory ActivityCategory => ActivityCategory.Created;

    [JsonConstructor]
    public ModuleSwitchSeededEvent(
        Guid id,
        string name,
        bool isEnabled,
        EventActor actor,
        Instant timestamp)
        : base(actor, "1.0")
    {
        Id = id;
        Name = name;
        IsEnabled = isEnabled;

        Timestamp = timestamp;
    }

    /// <summary>The module switch's id.</summary>
    public Guid Id { get; }

    /// <summary>The module's key.</summary>
    public string Name { get; }

    /// <summary>Whether the module was seeded on.</summary>
    public bool IsEnabled { get; }

    [JsonIgnore]
    public string AggregateType => "ModuleSwitch";

    [JsonIgnore]
    public Guid AggregateId => Id;
}
