using Wayd.Common.Application.Requests.Organization;

namespace Wayd.Organization.Application.Teams.Queries;

public sealed class GetTeamStructureQueryHandler(IOrganizationDbContext organizationDbContext)
    : IQueryHandler<GetTeamStructureQuery, TeamStructure?>
{
    private readonly IOrganizationDbContext _organizationDbContext = organizationDbContext;

    public async Task<TeamStructure?> Handle(GetTeamStructureQuery request, CancellationToken cancellationToken)
    {
        var rootExists = await _organizationDbContext.BaseTeams
            .AnyAsync(t => t.Id == request.TeamId, cancellationToken);

        if (!rootExists)
            return null;

        // Every edge in the window, then walked in memory: teams number in the hundreds, and a recursive
        // query is provider-specific SQL for no gain.
        var memberships = (await _organizationDbContext.BaseTeams
                .SelectMany(t => t.ParentMemberships)
                .Where(m => !m.IsDeleted
                    && m.DateRange.Start <= request.To
                    && (m.DateRange.End == null || request.From <= m.DateRange.End))
                .Select(m => new { m.SourceId, m.TargetId, m.DateRange.Start, m.DateRange.End })
                .ToListAsync(cancellationToken))
            .Select(m => new TeamStructureMembership(m.SourceId, m.TargetId, m.Start, m.End))
            .ToList();

        var childEdgesByParentId = memberships.ToLookup(m => m.ParentId);

        var teamIds = new HashSet<Guid> { request.TeamId };
        var subtreeEdges = new List<TeamStructureMembership>();
        var pending = new Queue<Guid>([request.TeamId]);

        // A team reached twice (it moved between two parents in the window) is walked once; only bad data
        // can produce a cycle, and the visited set stops that too.
        while (pending.TryDequeue(out var parentId))
        {
            foreach (var edge in childEdgesByParentId[parentId])
            {
                subtreeEdges.Add(edge);
                if (teamIds.Add(edge.ChildId))
                    pending.Enqueue(edge.ChildId);
            }
        }

        return await TeamStructureReader.Read(_organizationDbContext, request.TeamId, subtreeEdges, request.From, request.To, cancellationToken);
    }
}
