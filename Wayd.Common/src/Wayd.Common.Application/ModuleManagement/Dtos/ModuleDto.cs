using Wayd.Common.Domain.ModuleManagement;

namespace Wayd.Common.Application.ModuleManagement.Dtos;

/// <summary>
/// A module as the Modules page shows it: its definition in code, what it requires and what requires it, and
/// whether it is on.
/// </summary>
public sealed record ModuleDto
{
    /// <summary>The module's kebab-case key, which the code gates on.</summary>
    public required string Name { get; init; }

    /// <summary>The module's display name.</summary>
    public required string DisplayName { get; init; }

    /// <summary>What the module adds.</summary>
    public required string Description { get; init; }

    /// <summary>Whether the module is on for the whole organization.</summary>
    public required bool IsEnabled { get; init; }

    /// <summary>The modules that must be on for this one to be on, by key.</summary>
    public required IReadOnlyList<ModuleReferenceDto> RequiredModules { get; init; }

    /// <summary>The parts of the always-on platform the module needs, by display name.</summary>
    public required IReadOnlyList<string> RequiredPlatform { get; init; }

    /// <summary>The modules that require this one, which must be off before it can be turned off.</summary>
    public required IReadOnlyList<ModuleReferenceDto> RequiredBy { get; init; }

    /// <summary>The state first-run setup offers for the module before the administrator chooses.</summary>
    public required bool StateForNewInstance { get; init; }

    /// <summary>The module described for a page, with <paramref name="isEnabled"/> as its state.</summary>
    public static ModuleDto From(ModuleDefinition module, bool isEnabled) => new()
    {
        Name = module.Name,
        DisplayName = module.DisplayName,
        Description = module.Description,
        IsEnabled = isEnabled,
        RequiredModules = [.. module.RequiredModules.Select(Modules.Find).OfType<ModuleDefinition>().Select(ModuleReferenceDto.From)],
        RequiredPlatform = [.. module.RequiredPlatform.Select(p => p.GetDisplayName())],
        RequiredBy = [.. ModuleRequirements.RequiredBy(module).Select(ModuleReferenceDto.From)],
        StateForNewInstance = module.StateForNewInstance,
    };
}

/// <summary>Another module, named where one module refers to it.</summary>
public sealed record ModuleReferenceDto
{
    /// <summary>The module's key.</summary>
    public required string Name { get; init; }

    /// <summary>The module's display name.</summary>
    public required string DisplayName { get; init; }

    /// <summary>The reference for <paramref name="module"/>.</summary>
    public static ModuleReferenceDto From(ModuleDefinition module) => new() { Name = module.Name, DisplayName = module.DisplayName };
}
