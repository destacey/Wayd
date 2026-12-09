using Wayd.Common.Domain.Scoring;

using Mapster;
namespace Wayd.Common.Application.Scoring.ScoringModels.Dtos;

/// <summary>One rating level of a scoring scale, such as Very High = 5.</summary>
public sealed record ScoringRatingLevelDto : IMapFrom<ScoringRatingLevel>
{
    /// <summary>The rating level's id.</summary>
    public Guid Id { get; set; }

    /// <summary>The label shown when choosing the level.</summary>
    public required string Label { get; set; }

    /// <summary>The number a rating at this level contributes to the criterion's token in formulas.</summary>
    public decimal Value { get; set; }

    /// <summary>Position of the level within its scale, starting at 1.</summary>
    public int Order { get; set; }
}
