using Wayd.Common.Domain.FeatureManagement;

namespace Wayd.Common.Domain.ModuleManagement;

/// <summary>
/// A module as the code declares it: a part of Wayd an administrator turns on or off as a whole, and what it
/// cannot be on without.
/// </summary>
/// <param name="Name">
/// The kebab-case key the code gates on and the module's switch is stored under. Never rename it: a renamed
/// key is a new module, seeded afresh.
/// </param>
/// <param name="DisplayName">The name shown on the Modules page.</param>
/// <param name="Description">What the module adds, shown beneath its name.</param>
/// <param name="Code">
/// The prefix of the module's assemblies (<c>Wayd.ProductManagement</c>). <c>ModuleRequirementTests</c> holds the
/// assemblies under it to <paramref name="RequiredModules"/>: they may reference no other module's.
/// </param>
/// <param name="FlagGroup">
/// The <see cref="FeatureFlagModule"/> whose flags belong to this module. Each of them reads as off while the
/// module is off, whatever its own state.
/// </param>
/// <param name="RequiredModules">The modules that must be on for this one to be on.</param>
/// <param name="RequiredPlatform">The parts of the platform the module needs. The platform is always on, so these are shown, never enforced.</param>
/// <param name="StateForExistingInstance">
/// The state an instance that already has users gets when the module first appears. A key a stored feature flag
/// already had keeps that flag's state instead.
/// </param>
/// <param name="StateForNewInstance">
/// The state first-run setup offers for the module before the administrator chooses, and the state the module
/// has until setup completes.
/// </param>
public sealed record ModuleDefinition(
    string Name,
    string DisplayName,
    string Description,
    string Code,
    FeatureFlagModule FlagGroup,
    IReadOnlyList<string> RequiredModules,
    IReadOnlyList<PlatformCapability> RequiredPlatform,
    bool StateForExistingInstance,
    bool StateForNewInstance);
