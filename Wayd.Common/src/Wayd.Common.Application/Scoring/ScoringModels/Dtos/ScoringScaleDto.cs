using Mapster;
using Wayd.Common.Domain.Scoring;

namespace Wayd.Common.Application.Scoring.ScoringModels.Dtos;

/// <summary>
/// A named rating scale of a scoring model, such as Fibonacci; criteria rated against it choose one of its levels.
/// </summary>
public sealed record ScoringScaleDto : IMapFrom<ScoringScale>
{
    /// <summary>The scale's id.</summary>
    public Guid Id { get; set; }

    /// <summary>The scale's name, unique within the model.</summary>
    public required string Name { get; set; }

    /// <summary>Position of the scale within the model, starting at 1.</summary>
    public int Order { get; set; }

    /// <summary>The scale's rating levels, in display order.</summary>
    public required List<ScoringRatingLevelDto> Levels { get; set; }

    public void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<ScoringScale, ScoringScaleDto>()
            .Map(dest => dest.Levels, src => src.Levels.OrderBy(l => l.Order));
    }
}
