using Wayd.Common.Application.Scoring.ScoringModels.Dtos;
using Wayd.Common.Domain.Scoring.Enums;
using Wayd.ProjectPortfolioManagement.Application.Portfolios.Ranking.Dtos;
using Wayd.ProjectPortfolioManagement.Application.Projects.Scoring.Dtos;

namespace Wayd.ProjectPortfolioManagement.Application.Portfolios.Ranking.Queries;

/// <summary>
/// Loads the per-project score breakdown for a portfolio's ranking board: the portfolio's current
/// scoring model definition (for column headers) and, per project, the criterion ratings and output
/// values from its current score — when that score was taken with the portfolio's model, flagged for a re-score
/// when it was taken with an earlier version. Returns null when the portfolio does not exist.
/// </summary>
public sealed record GetPortfolioRankingScoreboardQuery(Guid PortfolioId)
    : IQuery<PortfolioRankingScoreboardDto?>;

public sealed class GetPortfolioRankingScoreboardQueryHandler(
    IProjectPortfolioManagementDbContext ppmDbContext)
    : IQueryHandler<GetPortfolioRankingScoreboardQuery, PortfolioRankingScoreboardDto?>
{
    private readonly IProjectPortfolioManagementDbContext _ppmDbContext = ppmDbContext;

    public async Task<PortfolioRankingScoreboardDto?> Handle(GetPortfolioRankingScoreboardQuery request, CancellationToken cancellationToken)
    {
        var portfolio = await _ppmDbContext.Portfolios
            .Where(p => p.Id == request.PortfolioId)
            .Select(p => new { p.ScoringModelFamilyId })
            .FirstOrDefaultAsync(cancellationToken);

        if (portfolio is null)
            return null;

        var result = new PortfolioRankingScoreboardDto();

        // No assigned model → no breakdown columns; the board still renders rank/name/status.
        if (portfolio.ScoringModelFamilyId is not { } familyId)
            return result;

        result.ScoringModel = await _ppmDbContext.ScoringModels
            .AsSplitQuery()
            .Where(m => m.FamilyId == familyId && m.State == ScoringModelVersionState.Active)
            .ProjectToType<ScoringModelDetailsDto>()
            .FirstOrDefaultAsync(cancellationToken);

        // The portfolio's project ids (ProjectScore has no Project navigation, so filter scores by id).
        var projectIds = await _ppmDbContext.Projects
            .Where(p => p.PortfolioId == request.PortfolioId)
            .Select(p => p.Id)
            .ToListAsync(cancellationToken);

        // Each project's current score id (highest Sequence). Resolve the id first and load the snapshot
        // after: EF translates group-by + First() only when scalars are projected, not child collections.
        var currentScoreIds = await _ppmDbContext.ProjectScores
            .Where(s => projectIds.Contains(s.ProjectId))
            .GroupBy(s => s.ProjectId)
            .Select(g => g.OrderByDescending(s => s.Sequence).First().Id)
            .ToListAsync(cancellationToken);

        if (result.ScoringModel is null)
            return result;

        // Current scores taken with any version of the portfolio's model; one from an earlier version is flagged
        // rather than hidden. A score from another model shares nothing with these headers, so it is left out.
        var versionId = result.ScoringModel.VersionId;
        var familyVersionIds = _ppmDbContext.ScoringModels
            .Where(m => m.FamilyId == familyId)
            .Select(m => m.Id);
        result.Projects = await _ppmDbContext.ProjectScores
            .AsSplitQuery()
            .Where(s => currentScoreIds.Contains(s.Id) && familyVersionIds.Contains(s.ScoringModelId))
            .Select(s => new ProjectRankingScoreDto
            {
                ProjectId = s.ProjectId,
                ScoringModelVersion = s.ScoringModelVersion,
                NeedsRescore = s.ScoringModelId != versionId,
                Ratings = s.Ratings
                    .OrderBy(r => r.Order)
                    .Select(r => new ProjectScoreRatingDto
                    {
                        CriterionId = r.CriterionId,
                        CriterionName = r.CriterionName,
                        CriterionToken = r.CriterionToken,
                        RatingValue = r.RatingValue,
                        RatingLevelId = r.RatingLevelId,
                        RatingLevelLabel = r.RatingLevelLabel,
                        Order = r.Order,
                    })
                    .ToList(),
                Outputs = s.Outputs
                    .OrderBy(o => o.Order)
                    .Select(o => new ProjectScoreOutputDto
                    {
                        Token = o.Token,
                        Name = o.Name,
                        Value = o.Value,
                        IsPrimary = o.IsPrimary,
                        Order = o.Order,
                    })
                    .ToList(),
            })
            .ToListAsync(cancellationToken);

        return result;
    }
}
