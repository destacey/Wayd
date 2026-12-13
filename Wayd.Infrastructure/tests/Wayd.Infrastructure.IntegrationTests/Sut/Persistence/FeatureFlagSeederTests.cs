using Microsoft.EntityFrameworkCore;
using Moq;
using Wayd.Common.Application.Interfaces;
using NodaTime;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.FeatureManagement;
using Wayd.Common.Domain.ModuleManagement;
using Wayd.Infrastructure.IntegrationTests.Infrastructure;
using Wayd.Infrastructure.Persistence.Initialization;

namespace Wayd.Infrastructure.IntegrationTests.Sut.Persistence;

/// <summary>
/// Proves the stored flags end up matching the code: stale ones take their definition without losing
/// their enabled state, retired ones are archived and turned off, and missing ones are created.
/// </summary>
[Collection(nameof(SqlServerTestCollection))]
public sealed class FeatureFlagSeederTests(SqlServerDbContextFixture fixture)
{
    private readonly SqlServerDbContextFixture _fixture = fixture;

    [Fact]
    public async Task Initialize_MakesTheStoredFlagsMatchTheirDefinitions()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using (var setup = _fixture.CreateContext())
        {
            await setup.FeatureFlags.ExecuteDeleteAsync(ct);

            var stale = FeatureFlag.Create(new FeatureFlagDefinition(
                FeatureFlags.Names.PlanningPoker, "Old Name", "Old description", FeatureFlagModule.Platform, DefaultEnabled: true)).Value;
            var archived = FeatureFlag.Create(FeatureFlags.StoryMaps).Value;
            archived.Archive();
            var retired = FeatureFlag.Create(new FeatureFlagDefinition(
                "retired-flag", "Retired", "No longer in code.", FeatureFlagModule.Platform, DefaultEnabled: true)).Value;

            setup.FeatureFlags.AddRange(stale, archived, retired);
            await setup.SaveChangesAsync(ct);
        }

        // Act
        await using (var context = _fixture.CreateContext())
        {
            await new FeatureFlagSeeder().Initialize(context, Mock.Of<IDateTimeProvider>(), ct);
        }

        // Assert
        await using var verify = _fixture.CreateContext();
        var flags = await verify.FeatureFlags.AsNoTracking().ToDictionaryAsync(f => f.Name, ct);

        flags.Keys.Should().BeEquivalentTo(FeatureFlags.All.Select(d => d.Name).Append("retired-flag"));

        foreach (var definition in FeatureFlags.All)
        {
            var flag = flags[definition.Name];
            flag.DisplayName.Should().Be(definition.DisplayName);
            flag.Description.Should().Be(definition.Description);
            flag.Module.Should().Be(definition.Module);
            flag.IsArchived.Should().BeFalse();
        }

        flags[FeatureFlags.Names.PlanningPoker].IsEnabled.Should().BeTrue();
        flags[FeatureFlags.Names.StoryMaps].IsEnabled.Should().BeFalse();
        flags["retired-flag"].IsArchived.Should().BeTrue();
        flags["retired-flag"].IsEnabled.Should().BeFalse();
    }

    [Fact]
    public async Task Initialize_SeedsMissingModules_FromAFormerFlagOfTheSameKey_AndKeepsAStoredState()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using (var setup = _fixture.CreateContext())
        {
            setup.ModuleSwitches.RemoveRange(await setup.ModuleSwitches.ToListAsync(ct));
            await setup.FeatureFlags.Where(f => f.Name == Modules.Names.DemandManagement).ExecuteDeleteAsync(ct);

            var formerFlag = FeatureFlag.Create(new FeatureFlagDefinition(
                Modules.Names.DemandManagement, "Demand Management", "The former module switch.", FeatureFlagModule.DemandManagement, DefaultEnabled: true)).Value;
            setup.FeatureFlags.Add(formerFlag);
            setup.ModuleSwitches.Add(ModuleSwitch.Seed(Modules.ProductManagement, true, EventActor.System, Instant.FromUtc(2026, 1, 1, 0, 0)));
            await setup.SaveChangesAsync(ct);
        }

        // Act
        await using (var context = _fixture.CreateContext())
        {
            await new FeatureFlagSeeder().Initialize(context, Mock.Of<IDateTimeProvider>(), ct);
        }

        // Assert
        await using var verify = _fixture.CreateContext();
        var modules = await verify.ModuleSwitches.AsNoTracking().ToDictionaryAsync(m => m.Name, ct);
        modules.Keys.Should().BeEquivalentTo(Modules.All.Select(m => m.Name));
        modules[Modules.Names.DemandManagement].IsEnabled.Should().BeTrue("the module takes the state its former flag held");
        modules[Modules.Names.ProductManagement].IsEnabled.Should().BeTrue("a stored module state is never changed");

        var former = await verify.FeatureFlags.AsNoTracking().SingleAsync(f => f.Name == Modules.Names.DemandManagement, ct);
        former.IsArchived.Should().BeTrue();
        former.IsEnabled.Should().BeFalse();
    }
}
