using Wayd.Common.Application.FeatureManagement.Dtos;
using Wayd.Common.Domain.ModuleManagement;

namespace Wayd.Common.Application.FeatureManagement.Queries;

/// <summary>
/// Every flag and module that is on, by name, as the client gates on them. A flag whose module is off is left out,
/// as the server reads it.
/// </summary>
public sealed record GetClientFeatureFlagsQuery : IQuery<List<ClientFeatureFlagDto>>;

public sealed class GetClientFeatureFlagsQueryHandler(IFeatureManagementDbContext dbContext) : IQueryHandler<GetClientFeatureFlagsQuery, List<ClientFeatureFlagDto>>
{
    private readonly IFeatureManagementDbContext _dbContext = dbContext;

    public async Task<List<ClientFeatureFlagDto>> Handle(GetClientFeatureFlagsQuery request, CancellationToken cancellationToken)
    {
        var modules = await _dbContext.ModuleSwitches
            .AsNoTracking()
            .Where(m => m.IsEnabled)
            .Select(m => m.Name)
            .ToListAsync(cancellationToken);
        var enabledModules = modules.ToHashSet(StringComparer.OrdinalIgnoreCase);

        var flags = await _dbContext.FeatureFlags
            .AsNoTracking()
            .Where(f => f.IsEnabled && !f.IsArchived)
            .Select(f => new { f.Name, f.Module })
            .ToListAsync(cancellationToken);

        return [.. flags
            .Where(f => Modules.For(f.Module) is not { } module || enabledModules.Contains(module.Name))
            .Select(f => f.Name)
            .Concat(Modules.All.Where(m => enabledModules.Contains(m.Name)).Select(m => m.Name))
            .Order(StringComparer.Ordinal)
            .Select(name => new ClientFeatureFlagDto { Name = name, IsEnabled = true })];
    }
}
