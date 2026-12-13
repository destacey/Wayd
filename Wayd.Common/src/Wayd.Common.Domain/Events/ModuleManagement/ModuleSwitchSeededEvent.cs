using System.Text.Json.Serialization;
using NodaTime;

namespace Wayd.Common.Domain.Events.ModuleManagement;

/// <summary>
/// A module's switch was first stored, in the state its definition declares for this instance, the state a
/// feature flag of the same key held, or the state chosen during first-run setup.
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
