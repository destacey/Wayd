using Wayd.Common.Application.Persistence;
using Wayd.Common.Domain.FeatureManagement;
using Wayd.Common.Domain.ModuleManagement;

namespace Wayd.Common.Application.FeatureManagement;

/// <summary>The stored feature flags and module switches, which one reader serves to every gate.</summary>
public interface IFeatureManagementDbContext : IWaydDbContext
{
    DbSet<FeatureFlag> FeatureFlags { get; }

    DbSet<ModuleSwitch> ModuleSwitches { get; }
}
