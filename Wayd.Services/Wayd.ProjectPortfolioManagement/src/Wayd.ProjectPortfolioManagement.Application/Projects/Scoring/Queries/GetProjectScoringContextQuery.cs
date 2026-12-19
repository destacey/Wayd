using Wayd.Common.Application.Scoring.ScoringModels.Dtos;
using Wayd.Common.Domain.Scoring.Enums;
using Wayd.ProjectPortfolioManagement.Application.Projects.Scoring.Dtos;

namespace Wayd.ProjectPortfolioManagement.Application.Projects.Scoring.Queries;

public sealed record GetProjectScoringContextQuery(Guid ProjectId)
    : IQuery<ProjectScoringContextDto?>;

public sealed class GetProjectScoringContextQueryHandler(
    IProjectPortfolioManagementDbContext ppmDbContext)
    : IQueryHandler<GetProjectScoringContextQuery, ProjectScoringContextDto?>
{
    private readonly IProjectPortfolioManagementDbContext _ppmDbContext = ppmDbContext;

    public async Task<ProjectScoringContextDto?> Handle(GetProjectScoringContextQuery request, CancellationToken cancellationToken)
    {
        // Project a nullable wrapper so a missing project (null) is distinguishable from a project whose
        // portfolio has no model assigned (present, ScoringModelFamilyId == null). The former returns 404.
        var project = await _ppmDbContext.Projects
            .AsNoTracking()
            .Where(p => p.Id == request.ProjectId)
            .Select(p => new { p.Portfolio!.ScoringModelFamilyId })
            .FirstOrDefaultAsync(cancellationToken);

        if (project is null)
            return null;

        var familyId = project.ScoringModelFamilyId;
        var context = new ProjectScoringContextDto();

        if (familyId is not null)
        {
            // The family's current version, which the next score is taken with.
            var model = await _ppmDbContext.ScoringModels
                .AsNoTracking()
                .AsSplitQuery()
                .Include(m => m.Family)
                .Include(m => m.Criteria)
                .Include(m => m.Scales).ThenInclude(s => s.Levels)
                .Include(m => m.Outputs)
                .FirstOrDefaultAsync(m => m.FamilyId == familyId.Value && m.State == ScoringModelVersionState.Active, cancellationToken);

            if (model is not null)
            {
                context.ScoringModel = model.Adapt<ScoringModelDetailsDto>();
                context.ScoringModelArchived = model.Family!.State == ScoringModelFamilyState.Archived;
            }
        }

        context.CurrentScore = await _ppmDbContext.ProjectScores
            .AsNoTracking()
            .Where(s => s.ProjectId == request.ProjectId)
            .OrderByDescending(s => s.Sequence)
            .ProjectToType<ProjectScoreDetailsDto>()
            .FirstOrDefaultAsync(cancellationToken);

        return context;
    }
}
