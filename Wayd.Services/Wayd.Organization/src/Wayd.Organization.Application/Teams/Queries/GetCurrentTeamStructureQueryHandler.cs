using Wayd.Common.Application.Requests.Organization;

namespace Wayd.Organization.Application.Teams.Queries;

public sealed class GetCurrentTeamStructureQueryHandler(IOrganizationDbContext organizationDbContext)
    : IQueryHandler<GetCurrentTeamStructureQuery, TeamStructure?>
{
    private readonly IOrganizationDbContext _organizationDbContext = organizationDbContext;

    public async Task<TeamStructure?> Handle(GetCurrentTeamStructureQuery request, CancellationToken cancellationToken)
    {
        var hierarchy = await CurrentTeamHierarchy.Load(_organizationDbContext, request.Today, cancellationToken);

        return hierarchy.Contains(request.TeamId)
            ? await TeamStructureReader.Read(
                _organizationDbContext, request.TeamId, hierarchy.MembershipsBeneath(request.TeamId), request.From, request.To, cancellationToken)
            : null;
    }
}
