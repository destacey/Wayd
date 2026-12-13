using Microsoft.EntityFrameworkCore;
using Wayd.Common.Domain.FeatureManagement;
using Wayd.Common.Domain.ModuleManagement;

namespace Wayd.Infrastructure.Persistence.Initialization;

/// <summary>
/// Makes the stored module switches and feature flags match <see cref="Modules"/> and <see cref="FeatureFlags"/>.
/// </summary>
/// <remarks>
/// <para>
/// Modules first: a declared module with no switch is stored off, and a stored state is never changed. An instance that
/// already had a module's data or its former flag was seeded by the migration that introduced the module
/// (<c>ModuleSwitchSeed</c>), so what is missing here is a new instance's module, which starts off.
/// </para>
/// <para>
/// Then flags: missing flags are created, each definition's name, description and module are reapplied, and flags
/// the code no longer defines are archived. Whether a flag is enabled is never changed, except that an archived
/// flag is turned off.
/// </para>
/// </remarks>
public class FeatureFlagSeeder : ICustomSeeder
{
    /// <inheritdoc />
    public async Task Initialize(WaydDbContext dbContext, IDateTimeProvider dateTimeProvider, CancellationToken cancellationToken)
    {
        await SeedModules(dbContext, dateTimeProvider, cancellationToken);
        await SeedFlags(dbContext, cancellationToken);
    }

    private static async Task SeedModules(WaydDbContext dbContext, IDateTimeProvider dateTimeProvider, CancellationToken cancellationToken)
    {
        var stored = await dbContext.ModuleSwitches
            .Select(m => m.Name)
            .ToListAsync(cancellationToken);
        var missing = Modules.All
            .Where(m => !stored.Contains(m.Name, StringComparer.OrdinalIgnoreCase))
            .ToList();
        if (missing.Count == 0)
            return;

        var timestamp = dateTimeProvider.Now;

        foreach (var module in missing)
            dbContext.ModuleSwitches.Add(ModuleSwitch.Seed(module, false, EventActor.System, timestamp));

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private static async Task SeedFlags(WaydDbContext dbContext, CancellationToken cancellationToken)
    {
        var definitions = FeatureFlags.All
            .ToDictionary(d => d.Name.Trim(), StringComparer.OrdinalIgnoreCase);

        var existing = await dbContext.FeatureFlags.ToListAsync(cancellationToken);
        var changed = false;

        foreach (var flag in existing)
        {
            if (definitions.Remove(flag.Name, out var definition))
                changed |= flag.SyncWith(definition);
            else if (!flag.IsArchived)
                changed |= flag.Archive().IsSuccess;
        }

        foreach (var definition in definitions.Values)
        {
            var result = FeatureFlag.Create(definition);
            if (result.IsFailure)
                throw new InvalidOperationException($"Feature flag definition '{definition.Name}' is invalid: {result.Error}");

            dbContext.FeatureFlags.Add(result.Value);
            changed = true;
        }

        if (changed)
            await dbContext.SaveChangesAsync(cancellationToken);
    }
}
