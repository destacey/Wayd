using Wayd.Common.Application.Dtos;
using Wayd.ProjectPortfolioManagement.Domain.Models.Scoring;

namespace Wayd.ProjectPortfolioManagement.Application.Projects.Scoring.Dtos;

/// <summary>One criterion rating within a recorded project score, frozen as it was at scoring time.</summary>
public sealed record ProjectScoreRatingDto : IMapFrom<ProjectScoreRating>
{
    /// <summary>The id of the scoring model criterion that was rated.</summary>
    public Guid CriterionId { get; set; }
    /// <summary>The criterion's name.</summary>
    public required string CriterionName { get; set; }
    /// <summary>The criterion's formula token: the identifier the model's formulas use for it.</summary>
    public required string CriterionToken { get; set; }
    /// <summary>The number used in the calculation: the chosen rating level's value, or a free numeric entry.</summary>
    public decimal RatingValue { get; set; }
    /// <summary>The id of the chosen rating level when the criterion is rated against a scale. Null for a free numeric entry.</summary>
    public Guid? RatingLevelId { get; set; }
    /// <summary>The chosen rating level's label. Null for a free numeric entry.</summary>
    public string? RatingLevelLabel { get; set; }
    /// <summary>The criterion's display order within the model.</summary>
    public int Order { get; set; }
}
