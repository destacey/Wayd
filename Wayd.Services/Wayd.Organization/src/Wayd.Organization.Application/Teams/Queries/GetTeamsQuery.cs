using Mapster;

namespace Wayd.Organization.Application.Teams.Queries;

public sealed record GetTeamsQuery : IQuery<IReadOnlyList<TeamListDto>>
{
    public GetTeamsQuery(bool includeInactive = false, IEnumerable<Guid>? ids = null)
    {
        IncludeInactive = includeInactive;
        TeamIds = ids?.ToList() ?? [];
    }

    public bool IncludeInactive { get; }
    public List<Guid> TeamIds { get; }
}

public sealed class GetTeamsQueryHandler(
    IOrganizationDbContext organizationDbContext,
    ISystemCalendar systemCalendar,
    TeamOwnerReader teamOwners)
    : IQueryHandler<GetTeamsQuery, IReadOnlyList<TeamListDto>>
{
    private readonly IOrganizationDbContext _organizationDbContext = organizationDbContext;
    private readonly ISystemCalendar _systemCalendar = systemCalendar;
    private readonly TeamOwnerReader _teamOwners = teamOwners;

    public async Task<IReadOnlyList<TeamListDto>> Handle(GetTeamsQuery request, CancellationToken cancellationToken)
    {
        var query = _organizationDbContext.Teams
            .AsQueryable();

        if (!request.IncludeInactive)
            query = query.Where(e => e.IsActive);

        if (request.TeamIds.Any())
            query = query.Where(e => request.TeamIds.Contains(e.Id));


        var today = await _systemCalendar.Today(cancellationToken);
        var cfg = TeamListDto.CreateTypeAdapterConfig(today);

        // Stable, so an MCP caller's offset slices the same list on every call.
        var teams = await query
            .OrderBy(t => t.Key)
            .ProjectToType<TeamListDto>(cfg)
            .ToListAsync(cancellationToken);

        var owners = await _teamOwners.OwnersOn([.. teams.Select(t => t.Id)], today, cancellationToken);
        foreach (var team in teams)
            team.Owner = owners.GetValueOrDefault(team.Id);

        return teams;
    }
}
