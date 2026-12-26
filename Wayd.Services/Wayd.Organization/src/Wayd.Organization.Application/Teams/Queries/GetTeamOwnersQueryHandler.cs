using Wayd.Common.Application.BusinessOrganizations.Ownership.Queries;
using Wayd.Common.Application.FeatureManagement;
using Wayd.Common.Application.Requests.Organization;
using Wayd.Common.Domain.FeatureManagement;
using Wayd.Organization.Domain;

namespace Wayd.Organization.Application.Teams.Queries;

public sealed class GetTeamOwnersQueryHandler(IDispatcher dispatcher, IFeatureFlags featureFlags)
    : IQueryHandler<GetTeamOwnersQuery, RecordOwners?>
{
    private readonly IDispatcher _dispatcher = dispatcher;
    private readonly IFeatureFlags _featureFlags = featureFlags;

    public async Task<RecordOwners?> Handle(GetTeamOwnersQuery request, CancellationToken cancellationToken)
    {
        if (!await _featureFlags.IsEnabled(FeatureFlags.Names.BusinessOrganizations, cancellationToken))
            return null;

        var owners = await _dispatcher.Send(
            new GetRecordOwnersQuery(OrganizationOwnershipSubjects.Team.Key, request.TeamIds, request.From, request.To), cancellationToken);

        return owners.IsSuccess
            ? owners.Value
            : throw new InvalidOperationException($"The owners of teams could not be read: {owners.Error}");
    }
}
