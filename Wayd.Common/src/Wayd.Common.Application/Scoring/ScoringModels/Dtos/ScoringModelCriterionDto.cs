using Wayd.Common.Domain.Scoring;

using Mapster;
namespace Wayd.Common.Application.Scoring.ScoringModels.Dtos;

/// <summary>
/// A criterion of a scoring model: one input that items are rated on, referred to in formulas by its token.
/// </summary>
public sealed record ScoringModelCriterionDto : IMapFrom<ScoringModelCriterion>
{
    /// <summary>The criterion's id.</summary>
    public Guid Id { get; set; }

    /// <summary>The criterion's name, such as Business Value.</summary>
    public required string Name { get; set; }

    /// <summary>
    /// Short identifier formulas use to refer to the criterion's rating, such as BV; unique within the model across
    /// criteria and outputs.
    /// </summary>
    public required string Token { get; set; }

    /// <summary>What the criterion measures; null when none is given.</summary>
    public string? Description { get; set; }

    /// <summary>
    /// Optional weight, kept for reference only: the outputs' formulas, not weights, decide the score. Null when none
    /// is set.
    /// </summary>
    public decimal? Weight { get; set; }

    /// <summary>
    /// Id of the scale in the model's <c>scales</c> the criterion is rated against; null when it is rated by entering a
    /// number.
    /// </summary>
    public Guid? ScaleId { get; set; }

    /// <summary>Position of the criterion within the model, starting at 1.</summary>
    public int Order { get; set; }
}
