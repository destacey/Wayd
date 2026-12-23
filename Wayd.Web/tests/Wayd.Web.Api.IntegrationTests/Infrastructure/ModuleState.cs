using Microsoft.Extensions.DependencyInjection;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.ModuleManagement.Commands;

namespace Wayd.Web.Api.IntegrationTests.Infrastructure;

/// <summary>
/// Turns a module on or off. Every module of the harness database starts off; a test that turns one on turns it off
/// again when it ends.
/// </summary>
public static class ModuleState
{
    /// <summary>Turns the module to <paramref name="enabled"/>, acting as the harness administrator.</summary>
    public static async Task Set(WaydSqlServerApiFactory factory, string module, bool enabled)
    {
        using var scope = factory.Services.CreateScope();
        await scope.ActAsHarnessAdministrator();
        var switched = await scope.ServiceProvider.GetRequiredService<IDispatcher>().Send(
            new SetModuleStateCommand(module, enabled), TestContext.Current.CancellationToken);
        Assert.True(switched.IsSuccess, switched.IsFailure ? switched.Error : null);
    }
}
