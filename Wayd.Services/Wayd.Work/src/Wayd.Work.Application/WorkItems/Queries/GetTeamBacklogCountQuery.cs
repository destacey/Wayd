using System.Linq.Expressions;
using Wayd.Common.Application.Models.Organizations;
using Wayd.Work.Application.Extensions;
using Wayd.Work.Application.Persistence;
using Wayd.Work.Application.WorkItems.Dtos;

namespace Wayd.Work.Application.WorkItems.Queries;

/// <summary>
/// Counts the work items in a team's open backlog, which <see cref="GetTeamBacklogQuery"/> lists. An unknown team
/// counts zero, as its list is empty.
/// </summary>
public sealed record GetTeamBacklogCountQuery : IQuery<WorkItemCountDto>
{
    public GetTeamBacklogCountQuery(TeamIdOrCode teamIdOrCode)
    {
        TeamFilter = teamIdOrCode.CreateWorkTeamFilter<WorkItem>();
    }

    public Expression<Func<WorkItem, bool>> TeamFilter { get; }
}

public sealed class GetTeamBacklogCountQueryHandler(IWorkDbContext workDbContext) : IQueryHandler<GetTeamBacklogCountQuery, WorkItemCountDto>
{
    private readonly IWorkDbContext _workDbContext = workDbContext;

    public async Task<WorkItemCountDto> Handle(GetTeamBacklogCountQuery request, CancellationToken cancellationToken) =>
        new(await OpenWorkItems.In(_workDbContext.WorkItems.Where(request.TeamFilter)).CountAsync(cancellationToken));
}
