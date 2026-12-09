namespace Wayd.Web.Api.Models.Admin;

/// <summary>Turns a feature flag on or off.</summary>
public class ToggleFeatureFlagRequest
{
    /// <summary>The feature flag's id; must match the id in the route.</summary>
    public int Id { get; set; }

    /// <summary>True to turn the flag on, false to turn it off.</summary>
    public bool IsEnabled { get; set; }
}
