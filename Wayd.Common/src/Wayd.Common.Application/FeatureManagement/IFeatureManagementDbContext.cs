using Wayd.Common.Application.Persistence;
using Wayd.Common.Domain.FeatureManagement;
using Wayd.Common.Domain.ModuleManagement;

namespace Wayd.Common.Application.FeatureManagement;

/// <summary>The stored feature flags and module switches, which one reader serves to every gate.</summary>
public interface IFeatureManagementDbContext : IWaydDbContext
{
    DbSet<FeatureFlag> FeatureFlags { get; }

    DbSet<ModuleSwitch> ModuleSwitches { get; }

    /// <summary>
    /// Begins a unit of work for changing module switches, holding an update lock on all of them until it ends, so
    /// changes take turns: whether a module may change depends on the state of the others. Load the switches after
    /// this returns, so the load sees what the previous change saved.
    /// </summary>
    Task<IUnitOfWork> BeginModuleSwitchChange(CancellationToken cancellationToken);
}
