using Wayd.Common.Domain.Models.ProjectPortfolioManagement;

namespace Wayd.ProjectPortfolioManagement.Application.ProjectTasks.Queries;

/// <summary>
/// Gets the critical path for a project: the ordered ids of the tasks on it. Not yet implemented; it
/// always returns an empty list.
/// </summary>
public sealed record GetCriticalPathQuery(string ProjectIdOrKey) : IQuery<IReadOnlyList<Guid>>;

public sealed class GetCriticalPathQueryHandler(
    IProjectPortfolioManagementDbContext ppmDbContext,
    ILogger<GetCriticalPathQueryHandler> logger)
    : IQueryHandler<GetCriticalPathQuery, IReadOnlyList<Guid>>
{
    private readonly IProjectPortfolioManagementDbContext _ppmDbContext = ppmDbContext;
    private readonly ILogger<GetCriticalPathQueryHandler> _logger = logger;

    public async Task<IReadOnlyList<Guid>> Handle(GetCriticalPathQuery request, CancellationToken cancellationToken)
    {
        var projectId = await ResolveProjectId(request.ProjectIdOrKey, cancellationToken);
        if (projectId is null)
        {
            _logger.LogWarning("GetCriticalPath: Project with identifier '{ProjectIdOrKey}' not found.", request.ProjectIdOrKey);
            return Array.Empty<Guid>();
        }

        // TODO: implement the Critical Path Method; until then this returns an empty list. It should:
        // 1. Load all tasks with their dependencies and date ranges
        // 2. Calculate Early Start (ES) and Early Finish (EF) for each task (forward pass)
        // 3. Calculate Late Start (LS) and Late Finish (LF) for each task (backward pass)
        // 4. Calculate slack/float for each task (LS - ES or LF - EF)
        // 5. Identify critical tasks (tasks with zero slack)
        // 6. Return the ordered list of critical task IDs

        _logger.LogInformation("GetCriticalPath: Critical path calculation requested for project {ProjectId}. Returning empty stub result.", projectId);

        return [];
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
