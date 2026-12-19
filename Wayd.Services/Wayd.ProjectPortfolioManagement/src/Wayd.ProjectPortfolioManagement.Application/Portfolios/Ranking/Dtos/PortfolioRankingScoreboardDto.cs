using Wayd.Common.Application.Scoring.ScoringModels.Dtos;
using Wayd.ProjectPortfolioManagement.Application.Projects.Scoring.Dtos;

namespace Wayd.ProjectPortfolioManagement.Application.Portfolios.Ranking.Dtos;

/// <summary>
/// Score breakdown for a portfolio's ranking board: the portfolio's current scoring model definition
/// plus, per project, the criterion ratings and output values from that project's current score — when that
/// score was taken with the portfolio's model, on its current version or an earlier one. A score from an earlier
/// version is flagged as needing a re-score. Projects scored with a different model, or not yet scored, are left out.
/// </summary>
/// <remarks>
/// The client builds a column per criterion and per output from the model and places each value by its token,
/// which is what an earlier version's criteria and outputs share with the current one's; a token the earlier
/// version lacks leaves its cell blank. Omitted projects render blank breakdown cells.
/// </remarks>
public sealed record PortfolioRankingScoreboardDto
{
    /// <summary>The portfolio's current scoring model definition, or null if no model is assigned.</summary>
    public ScoringModelDetailsDto? ScoringModel { get; set; }

    /// <summary>Per-project score breakdown for the portfolio's model; projects with no score from it are omitted.</summary>
    public List<ProjectRankingScoreDto> Projects { get; set; } = [];
}

/// <summary>A single project's score breakdown for the ranking board, from its current score.</summary>
public sealed record ProjectRankingScoreDto
{
    /// <summary>The id of the project this breakdown belongs to.</summary>
    public Guid ProjectId { get; set; }

    /// <summary>The version of the portfolio's scoring model the score was taken with.</summary>
    public int ScoringModelVersion { get; set; }

    /// <summary>
    /// Whether the score was taken with an earlier version of the portfolio's scoring model, so it does not compare
    /// with scores from the current version until the project is scored again.
    /// </summary>
    public bool NeedsRescore { get; set; }

    /// <summary>Criterion ratings from the score, in the order of the version it was taken with.</summary>
    public List<ProjectScoreRatingDto> Ratings { get; set; } = [];

    /// <summary>Output values from the score, in the order of the version it was taken with.</summary>
    public List<ProjectScoreOutputDto> Outputs { get; set; } = [];
}
