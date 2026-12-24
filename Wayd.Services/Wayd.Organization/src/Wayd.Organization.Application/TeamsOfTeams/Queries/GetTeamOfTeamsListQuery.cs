using Mapster;
using Wayd.Organization.Application.Teams;

namespace Wayd.Organization.Application.TeamsOfTeams.Queries;

public sealed record GetTeamOfTeamsListQuery : IQuery<IReadOnlyList<TeamOfTeamsListDto>>
{
    public GetTeamOfTeamsListQuery(bool includeInactive = false, IEnumerable<Guid>? ids = null)
    {
        IncludeInactive = includeInactive;
        TeamIds = ids?.ToList() ?? [];
    }

    public bool IncludeInactive { get; }
    public List<Guid> TeamIds { get; }
}

public sealed class GetTeamOfTeamsListQueryHandler(
    IOrganizationDbContext organizationDbContext,
    ISystemCalendar systemCalendar,
    TeamOwnerReader teamOwners)
    : IQueryHandler<GetTeamOfTeamsListQuery, IReadOnlyList<TeamOfTeamsListDto>>
{
    private readonly IOrganizationDbContext _organizationDbContext = organizationDbContext;
    private readonly ISystemCalendar _systemCalendar = systemCalendar;
    private readonly TeamOwnerReader _teamOwners = teamOwners;

    public async Task<IReadOnlyList<TeamOfTeamsListDto>> Handle(GetTeamOfTeamsListQuery request, CancellationToken cancellationToken)
    {
        var query = _organizationDbContext.TeamOfTeams
            .AsQueryable();

        if (!request.IncludeInactive)
            query = query.Where(e => e.IsActive);

        if (request.TeamIds.Any())
            query = query.Where(e => request.TeamIds.Contains(e.Id));



        var today = await _systemCalendar.Today(cancellationToken);
        var cfg = TeamOfTeamsListDto.CreateTypeAdapterConfig(today);

        // Stable, so an MCP caller's offset slices the same list on every call.
        var teams = await query
            .OrderBy(t => t.Key)
            .ProjectToType<TeamOfTeamsListDto>(cfg)
            .ToListAsync(cancellationToken);

        var owners = await _teamOwners.OwnersOn([.. teams.Select(t => t.Id)], today, cancellationToken);
        foreach (var team in teams)
            team.Owner = owners.GetValueOrDefault(team.Id);

        return teams;
    }
}
