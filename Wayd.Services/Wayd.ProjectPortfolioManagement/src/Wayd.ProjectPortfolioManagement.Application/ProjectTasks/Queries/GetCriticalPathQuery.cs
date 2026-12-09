using Wayd.Common.Domain.Models.ProjectPortfolioManagement;
using Wayd.ProjectPortfolioManagement.Domain.Models;

namespace Wayd.ProjectPortfolioManagement.Application.ProjectTasks.Queries;

/// <summary>
/// Gets the critical path for a project as <see cref="CriticalPathCalculator"/> finds it: the tasks with no slack,
/// earliest first, and the dated tasks left out because they sit in or after a dependency loop. Both empty when the
/// project does not exist or has no dated tasks.
/// </summary>
public sealed record GetCriticalPathQuery(string ProjectIdOrKey) : IQuery<CriticalPath>;

public sealed class GetCriticalPathQueryHandler(
    IProjectPortfolioManagementDbContext ppmDbContext,
    ILogger<GetCriticalPathQueryHandler> logger)
    : IQueryHandler<GetCriticalPathQuery, CriticalPath>
{
    private readonly IProjectPortfolioManagementDbContext _ppmDbContext = ppmDbContext;
    private readonly ILogger<GetCriticalPathQueryHandler> _logger = logger;

    public async Task<CriticalPath> Handle(GetCriticalPathQuery request, CancellationToken cancellationToken)
    {
        var projectId = await ResolveProjectId(request.ProjectIdOrKey, cancellationToken);
        if (projectId is null)
        {
            _logger.LogWarning("GetCriticalPath: Project with identifier '{ProjectIdOrKey}' not found.", request.ProjectIdOrKey);
            return new CriticalPath([], []);
        }

        // Ordered by key number, so tasks that tie on the same day come back in a stable order.
        var tasks = await _ppmDbContext.ProjectTasks
            .Where(t => t.ProjectId == projectId)
            .OrderBy(t => t.Number)
            .Select(t => new CriticalPathTask(
                t.Id,
                t.ParentId,
                t.Type,
                t.Status,
                t.PlannedDateRange == null ? null : (LocalDate?)t.PlannedDateRange.Start,
                t.PlannedDateRange == null ? null : t.PlannedDateRange.End,
                t.PlannedDate,
                t.Successors.Where(d => d.RemovedOn == null).Select(d => d.SuccessorId).ToList()))
            .ToListAsync(cancellationToken);

        var criticalPath = CriticalPathCalculator.Calculate(tasks);

        if (criticalPath.CyclicTaskIds.Count > 0)
        {
            _logger.LogWarning(
                "GetCriticalPath: {Count} tasks of project {ProjectId} are in or after a dependency cycle and were left out of the critical path.",
                criticalPath.CyclicTaskIds.Count, projectId);
        }

        return criticalPath;
    }

    private async Task<Guid?> ResolveProjectId(string projectIdOrKey, CancellationToken cancellationToken)
    {
        if (Guid.TryParse(projectIdOrKey, out var id))
        {
            return id;
        }

        try
        {
            var key = new ProjectKey(projectIdOrKey);
            // Cast to Guid? or an unmatched key returns Guid.Empty, which the `is null` check above
            // accepts as a real project.
            var projectId = await _ppmDbContext.Projects
                .Where(p => p.Key == key)
                .Select(p => (Guid?)p.Id)
                .FirstOrDefaultAsync(cancellationToken);

            return projectId;
        }
        catch
        {
            return null;
        }
    }
}
