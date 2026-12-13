using Microsoft.EntityFrameworkCore;
using Wayd.Common.Domain.FeatureManagement;
using Wayd.Common.Domain.ModuleManagement;

namespace Wayd.Infrastructure.Persistence.Initialization;

/// <summary>
/// Makes the stored module switches and feature flags match <see cref="Modules"/> and <see cref="FeatureFlags"/>.
/// </summary>
/// <remarks>
/// <para>
/// Modules come first, because a module whose key a stored flag already had (<c>product-management</c>,
/// <c>demand-management</c>) takes that flag's state, and the flag is archived — and so turned off — below.
/// A module with no switch is stored in the state it declares for an instance with users
/// (<see cref="ModuleDefinition.StateForExistingInstance"/>) or, before first-run setup has created one, for a new
/// instance (<see cref="ModuleDefinition.StateForNewInstance"/>). A stored module state is never changed.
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

        var names = missing.Select(m => m.Name).ToList();
        var formerFlags = await dbContext.FeatureFlags
            .AsNoTracking()
            .Where(f => names.Contains(f.Name))
            .Select(f => new { f.Name, f.IsEnabled })
            .ToDictionaryAsync(f => f.Name, f => f.IsEnabled, StringComparer.OrdinalIgnoreCase, cancellationToken);
        var isExistingInstance = await dbContext.Users.AnyAsync(cancellationToken);
        var timestamp = dateTimeProvider.Now;

        foreach (var module in missing)
        {
            var isEnabled = formerFlags.TryGetValue(module.Name, out var flagState)
                ? flagState
                : isExistingInstance ? module.StateForExistingInstance : module.StateForNewInstance;

            dbContext.ModuleSwitches.Add(ModuleSwitch.Seed(module, isEnabled, EventActor.System, timestamp));
        }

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
