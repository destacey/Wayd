using Wayd.Common.Application.Dtos;
using Wayd.Common.Domain.Scoring;

using Mapster;
namespace Wayd.Common.Application.Scoring.ScoringModels.Dtos;

/// <summary>
/// A scoring model with its criteria, rating scales and outputs, each in display order. Returned by the get-scoring-
/// model endpoint.
/// </summary>
public sealed record ScoringModelDetailsDto : IMapFrom<ScoringModel>
{
    /// <summary>The scoring model's id.</summary>
    public Guid Id { get; set; }

    /// <summary>The scoring model's numeric key, unique across scoring models.</summary>
    public int Key { get; set; }

    /// <summary>The scoring model's name, such as WSJF.</summary>
    public required string Name { get; set; }

    /// <summary>What the model is for and when to use it.</summary>
    public required string Description { get; set; }

    /// <summary>
    /// The model's lifecycle state: 1 Proposed, still being defined and editable; 2 Active, available for scoring; 3
    /// Archived, kept for reference.
    /// </summary>
    public required SimpleNavigationDto State { get; set; }

    /// <summary>The criteria items are rated on, in display order.</summary>
    public required List<ScoringModelCriterionDto> Criteria { get; set; }

    /// <summary>The rating scales criteria can be rated against, in display order.</summary>
    public required List<ScoringScaleDto> Scales { get; set; }

    /// <summary>The computed outputs, in evaluation order; exactly one is the primary score.</summary>
    public required List<ScoringModelOutputDto> Outputs { get; set; }

    public void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<ScoringModel, ScoringModelDetailsDto>()
            .Map(dest => dest.State, src => SimpleNavigationDto.FromEnum(src.State))
            .Map(dest => dest.Criteria, src => src.Criteria.OrderBy(c => c.Order))
            .Map(dest => dest.Scales, src => src.Scales.OrderBy(s => s.Order))
            .Map(dest => dest.Outputs, src => src.Outputs.OrderBy(o => o.Order));
    }
}
