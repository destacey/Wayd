using Mapster;
using Microsoft.EntityFrameworkCore;
using Wayd.AppIntegration.Application.Connections.Dtos.Identities;
using Wayd.Common.Domain.AppIntegrations;
using Wayd.Common.Domain.Employees;

namespace Wayd.AppIntegration.Application.Connections.Queries.Identities;

/// <summary>
/// Every external identity seen in the outside system a connection reaches, by any connection to it, for the
/// connection's People tab.
/// </summary>
/// <param name="UnmappedOnly">Restricts to identities still awaiting an admin decision.</param>
public sealed record GetConnectionIdentityMappingsQuery(Guid ConnectionId, bool UnmappedOnly = false)
    : IQuery<List<ExternalIdentityMappingDto>>;

public sealed class GetConnectionIdentityMappingsQueryHandler(IAppIntegrationDbContext appIntegrationDbContext)
    : IQueryHandler<GetConnectionIdentityMappingsQuery, List<ExternalIdentityMappingDto>>
{
    private readonly IAppIntegrationDbContext _appIntegrationDbContext = appIntegrationDbContext;

    public async Task<List<ExternalIdentityMappingDto>> Handle(GetConnectionIdentityMappingsQuery request, CancellationToken cancellationToken)
    {
        var scope = await ConnectionIdentityScope.Resolve(_appIntegrationDbContext, request.ConnectionId, cancellationToken);
        if (scope is null)
            return [];

        var mappings = await _appIntegrationDbContext.ExternalIdentityMappings
            .AsNoTracking()
            .Include(m => m.Employee)
            .Where(scope.Includes())
            .ToListAsync(cancellationToken);

        // One row per person, before the unmapped filter: until a sync or the startup backfill merges them, a person
        // decided through another connection can still have an unmapped row from this one, which is not theirs to review.
        return ExternalIdentityMappingKeying.Kept(mappings)
            .Where(m => !request.UnmappedOnly || m.Status == ExternalIdentityMappingStatus.Unmapped)
            // Unmapped first: the queue exists to be emptied, so what needs a decision leads.
            // Within a status, most recently active first — those are the people who matter now.
            .OrderBy(m => m.Status == ExternalIdentityMappingStatus.Unmapped ? 0 : 1)
            .ThenByDescending(m => m.LastSeen)
            .ThenBy(m => m.Id)
            .Select(m => m.Adapt<ExternalIdentityMappingDto>())
            .ToList();
    }
}
