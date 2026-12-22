using Microsoft.Extensions.DependencyInjection;
using Wayd.Common.Application.Imports;
using Wayd.Common.Domain.ModuleManagement;
using Wayd.Web.Api.IntegrationTests.Infrastructure;

namespace Wayd.Web.Api.IntegrationTests.Sut;

/// <summary>
/// Holds every import of a module to the module's switch. The endpoints that apply, resume and retry a run are not
/// gated on a module, so an import that leaves <see cref="IImportDefinition.IsEnabled"/> at its default still
/// writes to a module that is off.
/// </summary>
[Collection(SqlServerApiTestCollection.Name)]
public sealed class ModuleImportTests(WaydSqlServerApiFactory factory)
{
    private readonly WaydSqlServerApiFactory _factory = factory;

    public static TheoryData<string> DeclaredModules() => [.. Modules.All.Select(m => m.Name)];

    [Theory]
    [MemberData(nameof(DeclaredModules))]
    public async Task EveryImportOfAModule_IsDisabled_WhileTheModuleIsOff(string name)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var module = Modules.Find(name)!;
        await ModuleState.Set(_factory, name, false);
        using var scope = _factory.Services.CreateScope();
        var imports = scope.ServiceProvider.GetServices<IImportDefinition>()
            .Where(d => d.GetType().Assembly.GetName().Name!.StartsWith(module.Code + ".", StringComparison.Ordinal))
            .ToList();

        // Act
        var enabled = new List<string>();
        foreach (var import in imports)
        {
            if (await import.IsEnabled(ct))
                enabled.Add(import.Key);
        }

        // Assert
        Assert.NotEmpty(imports);
        Assert.Empty(enabled);
    }
}
