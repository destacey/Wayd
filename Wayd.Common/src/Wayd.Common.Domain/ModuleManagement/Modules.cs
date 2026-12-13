using Wayd.Common.Domain.FeatureManagement;

namespace Wayd.Common.Domain.ModuleManagement;

/// <summary>
/// Every module the application knows, and the only source of what each is called, what it requires and the
/// state it is seeded with. On startup the seeder stores a switch for each module that has none and never
/// changes a stored state; the Modules page turns them on and off.
/// </summary>
/// <remarks>
/// A module that is off answers 404 on its endpoints, is gone from the menus, pages and home page, offers no MCP
/// tools or skills, runs no imports, sync or background jobs, and keeps its data. Its state is served through
/// the same reader as feature flags, under <see cref="ModuleDefinition.Name"/>, so <c>[FeatureGate]</c>,
/// <c>IFeatureFlags</c> and the client's <c>useFeatureFlag</c> gate on a module exactly as on a flag.
/// </remarks>
public static class Modules
{
    /// <summary>The product catalog, versions, releases and deployments.</summary>
    public static readonly ModuleDefinition ProductManagement = new(
        Names.ProductManagement,
        "Product Management",
        "The product catalog, versions, releases and deployments, and incidents on products.",
        Code: "Wayd.ProductManagement",
        FlagGroup: FeatureFlagModule.ProductManagement,
        RequiredModules: [],
        RequiredPlatform: [],
        StateForExistingInstance: false,
        StateForNewInstance: true);

    /// <summary>Intake requests and the desks that review them.</summary>
    public static readonly ModuleDefinition DemandManagement = new(
        Names.DemandManagement,
        "Demand Management",
        "Intake requests and the desks that review them.",
        Code: "Wayd.DemandManagement",
        FlagGroup: FeatureFlagModule.DemandManagement,
        RequiredModules: [],
        RequiredPlatform: [PlatformCapability.Employees],
        StateForExistingInstance: false,
        StateForNewInstance: true);

    private static readonly Lazy<IReadOnlyList<ModuleDefinition>> _all = new(() => typeof(Modules)
        .GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
        .Where(f => f.FieldType == typeof(ModuleDefinition))
        .Select(f => (ModuleDefinition)f.GetValue(null)!)
        .ToArray());

    /// <summary>Every module above, in declaration order.</summary>
    public static IReadOnlyList<ModuleDefinition> All => _all.Value;

    /// <summary>The module named <paramref name="name"/>, or null when no module has that key.</summary>
    public static ModuleDefinition? Find(string name) =>
        All.FirstOrDefault(m => string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>The module whose flags are grouped under <paramref name="group"/>, or null when they belong to none.</summary>
    public static ModuleDefinition? For(FeatureFlagModule group) =>
        All.FirstOrDefault(m => m.FlagGroup == group);

    /// <summary>Compile-time constant keys for use in attributes (<c>[FeatureGate]</c>).</summary>
    public static class Names
    {
        public const string ProductManagement = "product-management";
        public const string DemandManagement = "demand-management";
    }
}
