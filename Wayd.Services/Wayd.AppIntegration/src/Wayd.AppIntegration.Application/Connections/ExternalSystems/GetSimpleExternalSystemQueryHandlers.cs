using Wayd.Common.Application.Requests.AppIntegration;
using Wayd.Common.Domain.Interfaces.AppIntegrations;

namespace Wayd.AppIntegration.Application.Connections.ExternalSystems;

/// <summary>Reads one outside system for a module building its copy.</summary>
public sealed class GetSimpleExternalSystemQueryHandler(IAppIntegrationDbContext appIntegrationDbContext)
    : IQueryHandler<GetSimpleExternalSystemQuery, ISimpleExternalSystem?>
{
    private readonly IAppIntegrationDbContext _appIntegrationDbContext = appIntegrationDbContext;

    public async Task<ISimpleExternalSystem?> Handle(GetSimpleExternalSystemQuery request, CancellationToken cancellationToken)
    {
        return await _appIntegrationDbContext.ExternalSystems
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == request.Id, cancellationToken);
    }
}

/// <summary>Reads every outside system for the job that resyncs the modules' copies.</summary>
public sealed class GetSimpleExternalSystemsQueryHandler(IAppIntegrationDbContext appIntegrationDbContext)
    : IQueryHandler<GetSimpleExternalSystemsQuery, List<ISimpleExternalSystem>>
{
    private readonly IAppIntegrationDbContext _appIntegrationDbContext = appIntegrationDbContext;

    public async Task<List<ISimpleExternalSystem>> Handle(GetSimpleExternalSystemsQuery request, CancellationToken cancellationToken)
    {
        var systems = await _appIntegrationDbContext.ExternalSystems
            .AsNoTracking()
            .OrderBy(s => s.Id)
            .ToListAsync(cancellationToken);

        return [.. systems];
    }
}
