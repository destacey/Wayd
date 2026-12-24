using Mapster;

namespace Wayd.Organization.Application.Teams.Queries;

public sealed record GetTeamQuery : IQuery<TeamDetailsDto?>
{
    public GetTeamQuery(Guid teamId)
    {
        TeamId = teamId;
    }

    public GetTeamQuery(int teamKey)
    {
        TeamKey = teamKey;
    }

    public Guid? TeamId { get; }
    public int? TeamKey { get; }
}

public sealed class GetTeamQueryHandler(
    IOrganizationDbContext organizationDbContext,
    ILogger<GetTeamQueryHandler> logger,
    ISystemCalendar systemCalendar,
    TeamOwnerReader teamOwners)
    : IQueryHandler<GetTeamQuery, TeamDetailsDto?>
{
    private readonly IOrganizationDbContext _organizationDbContext = organizationDbContext;
    private readonly ILogger<GetTeamQueryHandler> _logger = logger;
    private readonly ISystemCalendar _systemCalendar = systemCalendar;
    private readonly TeamOwnerReader _teamOwners = teamOwners;

    public async Task<TeamDetailsDto?> Handle(GetTeamQuery request, CancellationToken cancellationToken)
    {
        var query = _organizationDbContext.Teams
            .AsQueryable();

        if (request.TeamId.HasValue)
        {
            query = query.Where(e => e.Id == request.TeamId.Value);
        }
        else if (request.TeamKey.HasValue)
        {
            query = query.Where(e => e.Key == request.TeamKey.Value);
        }
        else
        {
            var requestName = request.GetType().Name;
            var exception = new InternalServerException("No team id or local id provided.");

            _logger.LogError(exception, "Wayd Request: Exception for Request {Name}", requestName);
            throw exception;
        }

        var today = await _systemCalendar.Today(cancellationToken);
        var cfg = TeamDetailsDto.CreateTypeAdapterConfig(today);

        var team = await query
            .ProjectToType<TeamDetailsDto>(cfg)
            .FirstOrDefaultAsync(cancellationToken);
        if (team is not null)
            team.Owner = await _teamOwners.OwnerOn(team.Id, today, cancellationToken);

        return team;
    }
}
