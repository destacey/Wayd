using Mapster;
using Wayd.Organization.Application.Teams;

namespace Wayd.Organization.Application.TeamsOfTeams.Queries;

public sealed record GetTeamOfTeamsQuery : IQuery<TeamOfTeamsDetailsDto?>
{
    public GetTeamOfTeamsQuery(Guid teamId)
    {
        TeamOfTeamsId = teamId;
    }

    public GetTeamOfTeamsQuery(int teamKey)
    {
        TeamOfTeamsKey = teamKey;
    }

    public Guid? TeamOfTeamsId { get; }
    public int? TeamOfTeamsKey { get; }
}

public sealed class GetTeamOfTeamsQueryHandler(
    IOrganizationDbContext organizationDbContext,
    ILogger<GetTeamOfTeamsQueryHandler> logger,
    ISystemCalendar systemCalendar,
    TeamOwnerReader teamOwners)
    : IQueryHandler<GetTeamOfTeamsQuery, TeamOfTeamsDetailsDto?>
{
    private readonly IOrganizationDbContext _organizationDbContext = organizationDbContext;
    private readonly ILogger<GetTeamOfTeamsQueryHandler> _logger = logger;
    private readonly ISystemCalendar _systemCalendar = systemCalendar;
    private readonly TeamOwnerReader _teamOwners = teamOwners;

    public async Task<TeamOfTeamsDetailsDto?> Handle(GetTeamOfTeamsQuery request, CancellationToken cancellationToken)
    {
        var query = _organizationDbContext.TeamOfTeams
            .AsQueryable();

        if (request.TeamOfTeamsId.HasValue)
        {
            query = query.Where(e => e.Id == request.TeamOfTeamsId.Value);
        }
        else if (request.TeamOfTeamsKey.HasValue)
        {
            query = query.Where(e => e.Key == request.TeamOfTeamsKey.Value);
        }
        else
        {
            var requestName = request.GetType().Name;
            var exception = new InternalServerException("No id or local id provided.");

            _logger.LogError(exception, "Wayd Request: Exception for Request {Name}", requestName);
            throw exception;
        }

        var today = await _systemCalendar.Today(cancellationToken);
        var cfg = TeamOfTeamsDetailsDto.CreateTypeAdapterConfig(today);

        var team = await query
            .ProjectToType<TeamOfTeamsDetailsDto>(cfg)
            .FirstOrDefaultAsync(cancellationToken);
        if (team is not null)
            team.Owner = await _teamOwners.OwnerOn(team.Id, today, cancellationToken);

        return team;
    }
}
