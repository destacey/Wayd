using Mapster;
using Wayd.Common.Application.FeatureManagement.Dtos;
using Wayd.Common.Domain.ModuleManagement;

namespace Wayd.Common.Application.FeatureManagement.Queries;

/// <summary>The feature flags defined in code, by display name. Archived flags are left out.</summary>
public sealed record GetFeatureFlagsQuery : IQuery<List<FeatureFlagDto>>;

/// <summary>Reads the active feature flags for the Feature Flags page, with the state of the module each belongs to.</summary>
public sealed class GetFeatureFlagsQueryHandler(IFeatureManagementDbContext dbContext) : IQueryHandler<GetFeatureFlagsQuery, List<FeatureFlagDto>>
{
    private readonly IFeatureManagementDbContext _dbContext = dbContext;

    /// <inheritdoc />
    public async Task<List<FeatureFlagDto>> Handle(GetFeatureFlagsQuery request, CancellationToken cancellationToken)
    {
        var flags = await _dbContext.FeatureFlags
            .AsNoTracking()
            .Where(f => !f.IsArchived)
            .OrderBy(f => f.DisplayName)
            .ProjectToType<FeatureFlagDto>()
            .ToListAsync(cancellationToken);

        var modules = await _dbContext.ModuleSwitches
            .AsNoTracking()
            .Where(m => m.IsEnabled)
            .Select(m => m.Name)
            .ToListAsync(cancellationToken);
        var enabledModules = modules.ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var flag in flags)
        {
            if (Modules.For(flag.Module) is not { } module)
                continue;

            flag.ModuleName = module.Name;
            flag.IsModuleEnabled = enabledModules.Contains(module.Name);
        }

        return flags;
    }
}
