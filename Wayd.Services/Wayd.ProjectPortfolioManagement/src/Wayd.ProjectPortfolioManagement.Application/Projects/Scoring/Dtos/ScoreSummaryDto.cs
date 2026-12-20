using Wayd.Common.Application.Employees.Dtos;

namespace Wayd.ProjectPortfolioManagement.Application.Projects.Scoring.Dtos;

/// <summary>
/// A summary of a project's current score: the score, when it was recorded, who recorded it, and the
/// scoring model used.
/// </summary>
/// <remarks>
/// Denormalised onto the project so it can be shown without joining to the score history.
/// </remarks>
public sealed record ScoreSummaryDto
{
    /// <summary>The project's current score: the primary output value of its latest recorded score.</summary>
    public decimal Value { get; set; }
    /// <summary>When the score was recorded.</summary>
    public Instant ScoredOn { get; set; }
    /// <summary>The id of the scoring model the score was recorded against.</summary>
    public Guid ScoringModelId { get; set; }

    /// <summary>
    /// The employee who recorded the score. May be null if the scorer is not found.
    /// </summary>
    public EmployeeNavigationDto? ScoredBy { get; set; }
    /// <summary>The scoring model's name, as it was at scoring time.</summary>
    public required string ScoringModelName { get; set; }

    /// <summary>
    /// The version of the portfolio's scoring model the score was taken with; null when it was taken with another
    /// model, or the portfolio has none.
    /// </summary>
    public int? ScoringModelVersion { get; set; }

    /// <summary>
    /// Whether the score was taken with anything but the current version of the portfolio's scoring model (an
    /// earlier version, or another model), so it does not rank with the portfolio's other projects until the
    /// project is scored again. False when the portfolio has no scoring model.
    /// </summary>
    public bool NeedsRescore { get; set; }
}
