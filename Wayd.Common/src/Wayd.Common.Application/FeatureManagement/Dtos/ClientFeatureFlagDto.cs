using Mapster;
using Wayd.Common.Domain.FeatureManagement;

namespace Wayd.Common.Application.FeatureManagement.Dtos;

/// <summary>
/// A feature flag as the client needs it to show or hide gated features. Only enabled, non-archived flags are returned.
/// </summary>
public sealed record ClientFeatureFlagDto : IMapFrom<FeatureFlag>
{
    /// <summary>The flag's name, as used to gate features in code.</summary>
    public string Name { get; set; } = default!;

    /// <summary>Whether the flag is on; true for every flag returned, since only enabled flags are listed.</summary>
    public bool IsEnabled { get; set; }
}
