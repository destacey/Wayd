namespace Wayd.Common.Application.FeatureManagement.Dtos;

/// <summary>
/// A feature flag or module that is on, as the client needs it to show or hide what it gates. Only names that
/// are on are returned.
/// </summary>
public sealed record ClientFeatureFlagDto
{
    /// <summary>The flag's or module's name, as used to gate features in code.</summary>
    public string Name { get; set; } = default!;

    /// <summary>Whether the flag or module is on; true for every one returned, since only those that are on are listed.</summary>
    public bool IsEnabled { get; set; }
}
