using NodaTime;
using Wayd.Common.Domain.Data;
using Wayd.Common.Domain.Events.ModuleManagement;

namespace Wayd.Common.Domain.ModuleManagement;

/// <summary>
/// Whether a module declared in <see cref="Modules"/> is on. Only the state belongs to the organization; what the
/// module is and what it requires come from its definition.
/// </summary>
/// <remarks>
/// The id is derived from the module's key rather than generated, so a module's Activity can be read without
/// looking its row up, and two instances seeding at once collide on the key instead of both inserting.
/// </remarks>
public sealed class ModuleSwitch : BaseAuditableEntity<Guid>
{
    // Changing this gives every module a new id, orphaning its row and its activity history.
    private static readonly Guid _idNamespace = new("5b0f2a71-8c3e-4d96-a1f4-27c9e8d06b53");

    private ModuleSwitch() { }

    private ModuleSwitch(string name, bool isEnabled)
    {
        Id = IdFor(name);
        Name = name;
        IsEnabled = isEnabled;
    }

    /// <summary>The longest key the database stores.</summary>
    public const int NameMaxLength = 64;

    /// <summary>The module's key, <see cref="ModuleDefinition.Name"/>.</summary>
    public string Name { get; private init; } = default!;

    /// <summary>Whether the module is on for the whole organization.</summary>
    public bool IsEnabled { get; private set; }

    /// <summary>The id of the switch for the module named <paramref name="name"/>.</summary>
    public static Guid IdFor(string name) =>
        NameBasedUuid.Create(_idNamespace, name.Trim().ToLowerInvariant());

    /// <summary>
    /// Stores the switch for a module that has none, in <paramref name="isEnabled"/>, the state its definition
    /// declares for this instance.
    /// </summary>
    public static ModuleSwitch Seed(ModuleDefinition module, bool isEnabled, EventActor actor, Instant timestamp)
    {
        var name = module.Name.Trim().ToLowerInvariant();
        var moduleSwitch = new ModuleSwitch(name, isEnabled);
        moduleSwitch.AddDomainEvent(new ModuleSwitchSeededEvent(moduleSwitch.Id, name, isEnabled, actor, timestamp));
        return moduleSwitch;
    }

    /// <summary>
    /// Turns the module on. Whether its requirements allow it is decided before, by <see cref="ModuleRequirements"/>.
    /// </summary>
    /// <returns>Whether the state changed.</returns>
    public bool TurnOn(EventActor actor, Instant timestamp)
    {
        if (IsEnabled)
            return false;

        IsEnabled = true;
        AddDomainEvent(new ModuleTurnedOnEvent(Id, Name, actor, timestamp));
        return true;
    }

    /// <summary>
    /// Turns the module off, keeping its data. Whether anything that requires it is still on is decided before, by
    /// <see cref="ModuleRequirements"/>.
    /// </summary>
    /// <returns>Whether the state changed.</returns>
    public bool TurnOff(EventActor actor, Instant timestamp)
    {
        if (!IsEnabled)
            return false;

        IsEnabled = false;
        AddDomainEvent(new ModuleTurnedOffEvent(Id, Name, actor, timestamp));
        return true;
    }
}
