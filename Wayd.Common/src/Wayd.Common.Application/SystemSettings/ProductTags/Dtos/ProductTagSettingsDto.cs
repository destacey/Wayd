namespace Wayd.Common.Application.SystemSettings.ProductTags.Dtos;

/// <summary>Organization-wide settings for tagging products. Returned by the product tag settings endpoints.</summary>
public sealed record ProductTagSettingsDto
{
    /// <summary>
    /// Whether anyone who can tag a product may also give it free tags — tags in no category, typed in while tagging.
    /// </summary>
    public bool AllowsFreeTags { get; init; }
}
