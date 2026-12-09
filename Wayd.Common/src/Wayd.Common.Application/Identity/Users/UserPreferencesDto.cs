namespace Wayd.Common.Application.Identity.Users;

/// <summary>
/// The signed-in user's UI preferences. Returned by and sent to the preferences endpoints; an update replaces both
/// values.
/// </summary>
public sealed record UserPreferencesDto
{
    /// <summary>
    /// Guided tours keyed by tour key, true for a tour the user has completed. A tour not listed counts as not
    /// completed.
    /// </summary>
    public Dictionary<string, bool> Tours { get; init; } = [];

    /// <summary>The user's theme customization; null to use the default theme.</summary>
    public UserThemeConfigDto? ThemeConfig { get; init; }
}

/// <summary>A user's theme customization.</summary>
public sealed record UserThemeConfigDto
{
    /// <summary>Primary brand color, as a CSS color such as #1677ff; null to use the default.</summary>
    public string? ColorPrimary { get; init; }

    /// <summary>Whether to use the compact layout, with tighter spacing and smaller components.</summary>
    public bool UseCompactAlgorithm { get; init; }
}
