using Microsoft.EntityFrameworkCore;
using Wayd.Common.Application.FeatureManagement;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.ModuleManagement;
using Wayd.Infrastructure.IntegrationTests.Infrastructure;

namespace Wayd.Infrastructure.IntegrationTests.Sut.Persistence;

/// <summary>
/// Proves that changes to module switches take turns: whether a module may change depends on the others' states, so
/// a second change must not read them until the first has committed.
/// </summary>
[Collection(nameof(SqlServerTestCollection))]
public sealed class ModuleSwitchLockTests(SqlServerDbContextFixture fixture)
{
    private readonly SqlServerDbContextFixture _fixture = fixture;

    [Fact]
    public async Task BeginModuleSwitchChange_WaitsForAnotherChange_AndThenReadsWhatItSaved()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var timestamp = Instant.FromUtc(2026, 1, 1, 0, 0);
        await using (var setup = _fixture.CreateContext())
        {
            await setup.ModuleSwitches.ExecuteDeleteAsync(ct);
            setup.ModuleSwitches.Add(ModuleSwitch.Seed(Modules.ProductManagement, false, EventActor.System, timestamp));
            await setup.SaveChangesAsync(ct);
        }

        await using var first = _fixture.CreateContext();
        await using var second = _fixture.CreateContext();
        var firstChange = await ((IFeatureManagementDbContext)first).BeginModuleSwitchChange(ct);
        (await first.ModuleSwitches.SingleAsync(ct)).TurnOn(EventActor.System, timestamp);
        await first.SaveChangesAsync(ct);

        // Act
        var waiting = ((IFeatureManagementDbContext)second).BeginModuleSwitchChange(ct);
        await Task.Delay(TimeSpan.FromSeconds(1), ct);
        var startedWhileHeld = waiting.IsCompleted;
        await firstChange.CommitAsync(ct);
        await firstChange.DisposeAsync();
        await using var secondChange = await waiting;
        var seen = await second.ModuleSwitches.AsNoTracking().SingleAsync(ct);

        // Assert
        startedWhileHeld.Should().BeFalse("the second change must wait for the first");
        seen.IsEnabled.Should().BeTrue();
    }
}
