using Wayd.Common.Extensions;
using Wayd.StrategicManagement.Domain.Models;

namespace Wayd.StrategicManagement.Application.StrategicThemes.Dtos;

/// <summary>A strategic theme offered for selection. The options are the active themes, plus archived ones when asked for, ordered by name.</summary>
public sealed record StrategicThemeOptionDto : IMapFrom<StrategicTheme>
{
    /// <summary>
    /// The unique identifier of the strategic theme.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// The name of the strategic theme, highlighting its focus or priority.
    /// </summary>
    public required string Name { get; set; }

    /// <summary>
    /// The current lifecycle state of the strategic theme.
    /// </summary>
    public required string State { get; set; }

    public void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<StrategicTheme, StrategicThemeOptionDto>()
            .Map(dest => dest.State, src => src.State.GetDisplayName());
    }
}
