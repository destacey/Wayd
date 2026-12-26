using NodaTime;
using Wayd.Common.Application.BusinessOrganizations.Dtos;
using Wayd.Common.Application.Requests.Organization;

namespace Wayd.Organization.Application.Teams.Queries;

public sealed class GetCurrentTeamOwnersQueryHandler(IOrganizationDbContext organizationDbContext, IDispatcher dispatcher)
    : IQueryHandler<GetCurrentTeamOwnersQuery, CurrentTeamOwners?>
{
    private readonly IOrganizationDbContext _organizationDbContext = organizationDbContext;
    private readonly IDispatcher _dispatcher = dispatcher;

    public async Task<CurrentTeamOwners?> Handle(GetCurrentTeamOwnersQuery request, CancellationToken cancellationToken)
    {
        var hierarchy = await CurrentTeamHierarchy.Load(_organizationDbContext, request.Today, cancellationToken);
        var sources = request.TeamIds.Distinct().ToDictionary(id => id, hierarchy.OwnerSource);

        var owners = await _dispatcher.Send(
            new GetTeamOwnersQuery(
                [.. sources.Values.Select(s => s.TeamId).Distinct()],
                sources.Values.Select(s => s.Date).Append(request.Today).Min(),
                request.Today),
            cancellationToken);
        if (owners is null)
            return null;

        return new CurrentTeamOwners(sources.ToDictionary(s => s.Key, s => OwnerOn(s.Value.TeamId, s.Value.Date)));

        BusinessOrganizationReferenceDto OwnerOn(Guid teamId, LocalDate date) =>
            owners.On(teamId, date) is { } period
                ? owners.Organizations[period.OrganizationId]
                : throw new InvalidOperationException($"The owner of team {teamId} on {date} was not read.");
    }
}
