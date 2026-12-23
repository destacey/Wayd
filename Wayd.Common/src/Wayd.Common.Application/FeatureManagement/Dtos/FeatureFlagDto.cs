using Mapster;
using Wayd.Common.Domain.FeatureManagement;

namespace Wayd.Common.Application.FeatureManagement.Dtos;

/// <summary>
/// A feature flag as the Feature Flags page shows it. Everything but <see cref="IsEnabled"/> and
/// <see cref="IsModuleEnabled"/> comes from the flag's definition in code.
/// </summary>
public sealed record FeatureFlagDto : IMapFrom<FeatureFlag>
{
    /// <summary>The flag's id, used to toggle it.</summary>
    public int Id { get; set; }

    /// <summary>The kebab-case key the code gates on.</summary>
    public string Name { get; set; } = default!;

    /// <summary>The flag's display name.</summary>
    public string DisplayName { get; set; } = default!;

    /// <summary>What turning the flag on makes available.</summary>
    public string? Description { get; set; }

    /// <summary>The area of the app the flag belongs to.</summary>
    public FeatureFlagModule Module { get; set; }

    /// <summary>
    /// The key of the module the flag belongs to, or null for a flag no module claims. Such a flag reads as off
    /// while its module is off.
    /// </summary>
    public string? ModuleName { get; set; }

    /// <summary>Whether the module the flag belongs to is on; true for a flag no module claims.</summary>
    public bool IsModuleEnabled { get; set; } = true;

    /// <summary>Whether the flag is turned on for the whole organization, apart from its module's state.</summary>
    public bool IsEnabled { get; set; }
}
