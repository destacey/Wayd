using Wayd.Common.Application.Interfaces.ExternalPeople;

namespace Wayd.AppIntegration.Application.Connections.Commands.Workday;

/// <summary>
/// Lazy-load query for the admin exclusions picker: returns every org of the requested
/// <c>Organization_Type_ID</c> from the tenant tied to <c>connectionId</c>. Backed by Workday's
/// <c>Get_Organizations</c> with a server-side type filter, so it stays cheap even on tenants with
/// thousands of supervisory orgs.
/// </summary>
// An ICommand<T> rather than an IQuery<T> so a failed SOAP call comes back as a Result, not an exception;
// the Command suffix satisfies the architecture-test rule, though it writes nothing.
public sealed record GetWorkdayOrgsByTypeCommand(Guid ConnectionId, string OrganizationTypeId) : ICommand<IReadOnlyList<DiscoveredOrg>>;

public sealed class GetWorkdayOrgsByTypeCommandHandler(
    IAppIntegrationDbContext appIntegrationDbContext,
    IWorkdayConnectionInitializer initializer) : ICommandHandler<GetWorkdayOrgsByTypeCommand, IReadOnlyList<DiscoveredOrg>>
{
    private readonly IAppIntegrationDbContext _appIntegrationDbContext = appIntegrationDbContext;
    private readonly IWorkdayConnectionInitializer _initializer = initializer;

    public async Task<Result<IReadOnlyList<DiscoveredOrg>>> Handle(GetWorkdayOrgsByTypeCommand request, CancellationToken cancellationToken)
    {
        var connection = await _appIntegrationDbContext.WorkdayConnections
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == request.ConnectionId, cancellationToken);
        if (connection is null)
            return Result.Failure<IReadOnlyList<DiscoveredOrg>>($"Workday connection {request.ConnectionId} not found.");

        var context = new WorkdayRequestContext(
            connection.Configuration.SoapEndpoint,
            connection.Configuration.TenantAlias,
            connection.Configuration.WsdlVersion,
            new WorkdayCredentials(connection.Configuration.IsuUsername, connection.Configuration.IsuPassword),
            connection.Configuration.WorkerKey,
            connection.Configuration.IncludeInactive,
            IncrementalUpdatedFrom: null,
            UseUserIdAsEmailFallback: connection.Configuration.UseUserIdAsEmailFallback,
            UsePreferredName: connection.Configuration.UsePreferredName,
            NormalizeNameCasing: connection.Configuration.NormalizeNameCasing,
            DepartmentOrganizationTypeId: connection.Configuration.DepartmentOrganizationTypeId,
            OrgExclusions: null);

        return await _initializer.GetOrganizationsByType(context, request.OrganizationTypeId, cancellationToken);
    }
}
