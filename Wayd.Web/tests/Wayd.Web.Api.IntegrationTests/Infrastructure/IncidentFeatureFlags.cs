using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Wayd.Common.Application.FeatureManagement;
using Wayd.Common.Application.FeatureManagement.Commands;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.ModuleManagement.Commands;
using Wayd.Common.Domain.FeatureManagement;
using Wayd.Common.Domain.ModuleManagement;

namespace Wayd.Web.Api.IntegrationTests.Infrastructure;

/// <summary>
/// Turns the product management module and the incident management flag on or off, which every incident command
/// and query needs on. A test that turns them on turns them off again when it ends.
/// </summary>
public static class IncidentFeatureFlags
{
    /// <summary>Turns the module and the flag to <paramref name="enabled"/>, acting as the harness administrator.</summary>
    public static async Task Set(WaydSqlServerApiFactory factory, bool enabled)
    {
        using var scope = factory.Services.CreateScope();
        await scope.ActAsHarnessAdministrator();
        var dispatcher = scope.ServiceProvider.GetRequiredService<IDispatcher>();

        var module = await dispatcher.Send(
            new SetModuleStateCommand(Modules.Names.ProductManagement, enabled), TestContext.Current.CancellationToken);
        Assert.True(module.IsSuccess, module.IsFailure ? module.Error : null);

        var flagId = await scope.ServiceProvider.GetRequiredService<IFeatureManagementDbContext>().FeatureFlags
            .Where(f => f.Name == FeatureFlags.Names.IncidentManagement)
            .Select(f => f.Id)
            .SingleAsync(TestContext.Current.CancellationToken);
        var toggled = await dispatcher.Send(new ToggleFeatureFlagCommand(flagId, enabled), TestContext.Current.CancellationToken);
        Assert.True(toggled.IsSuccess, toggled.IsFailure ? toggled.Error : null);
    }
}
