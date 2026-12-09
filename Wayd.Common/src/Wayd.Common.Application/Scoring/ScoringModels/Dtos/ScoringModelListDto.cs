using Wayd.Common.Application.Dtos;
using Wayd.Common.Domain.Scoring;

using Mapster;
namespace Wayd.Common.Application.Scoring.ScoringModels.Dtos;

/// <summary>A scoring model as listed, with counts of its parts in place of the parts themselves.</summary>
public sealed record ScoringModelListDto : IMapFrom<ScoringModel>
{
    /// <summary>The scoring model's id.</summary>
    public Guid Id { get; set; }

    /// <summary>The scoring model's numeric key, unique across scoring models.</summary>
    public int Key { get; set; }

    /// <summary>The scoring model's name, such as WSJF.</summary>
    public required string Name { get; set; }

    /// <summary>What the model is for and when to use it.</summary>
    public required string Description { get; set; }

    /// <summary>The model's lifecycle state: 1 Proposed, 2 Active or 3 Archived.</summary>
    public required SimpleNavigationDto State { get; set; }

    /// <summary>Number of criteria in the model.</summary>
    public int CriterionCount { get; set; }

    /// <summary>Number of rating scales in the model.</summary>
    public int ScaleCount { get; set; }

    /// <summary>Number of outputs in the model.</summary>
    public int OutputCount { get; set; }

    public void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<ScoringModel, ScoringModelListDto>()
            .Map(dest => dest.State, src => SimpleNavigationDto.FromEnum(src.State))
            .Map(dest => dest.CriterionCount, src => src.Criteria.Count)
            .Map(dest => dest.ScaleCount, src => src.Scales.Count)
            .Map(dest => dest.OutputCount, src => src.Outputs.Count);
    }
}
