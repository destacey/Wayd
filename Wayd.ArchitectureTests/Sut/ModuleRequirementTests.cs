using System.Reflection;
using AwesomeAssertions;
using NetArchTest.Rules;
using Wayd.ArchitectureTests.Helpers;
using Wayd.Common.Domain.ModuleManagement;

namespace Wayd.ArchitectureTests.Sut;

/// <summary>
/// Holds every module declared in <see cref="Modules"/> to what it says it requires: its code references no other
/// module's assemblies but those of the modules it declares in <see cref="ModuleDefinition.RequiredModules"/>.
/// </summary>
/// <remarks>
/// The server refuses to turn a module on while what it requires is off, so a requirement the code has and the
/// declaration does not would let a module run with a dependency switched off. Each module is checked against every
/// service assembly, declared module or not: until every area is a module, a reference to Work or Planning from
/// Product Management is as much a hidden requirement as one to Demand Management.
/// </remarks>
public class ModuleRequirementTests
{
    private static readonly Assembly[] ServiceAssemblies =
        [.. AssemblyHelper.GetServiceDomainAssemblies().Concat(AssemblyHelper.GetServiceApplicationAssemblies()).DistinctBy(a => a.FullName)];

    /// <summary>Areas that are not modules, but platform every module may use.</summary>
    private static readonly string[] PlatformPrefixes = ["Wayd.AppIntegration", "Wayd.Links"];

    public static TheoryData<string> DeclaredModules() => [.. Modules.All.Select(m => m.Name)];

    [Theory]
    [MemberData(nameof(DeclaredModules))]
    public void Module_ShouldHaveCode(string name)
    {
        // Arrange
        var module = Modules.Find(name)!;

        // Act
        var assemblies = AssembliesOf(module.Code);

        // Assert
        assemblies.Should().NotBeEmpty(
            "{0} declares its code under {1}, so the scan must find its assemblies to mean anything", name, module.Code);
    }

    [Theory]
    [MemberData(nameof(DeclaredModules))]
    public void Module_ShouldReferenceOnlyTheModulesItRequires(string name)
    {
        // Arrange
        var module = Modules.Find(name)!;
        var allowed = module.RequiredModules
            .Select(r => Modules.Find(r)!.Code)
            .Append(module.Code)
            .Concat(PlatformPrefixes)
            .ToArray();
        var others = ServiceAssemblies
            .Select(a => a.GetName().Name!)
            .Where(n => !allowed.Any(prefix => BelongsTo(n, prefix)))
            .ToArray();

        // Act
        var result = Types.InAssemblies(AssembliesOf(module.Code))
            .ShouldNot()
            .HaveDependencyOnAny(others)
            .GetResult();

        // Assert
        others.Should().NotBeEmpty("the scan must see the other modules to mean anything");
        result.IsSuccessful.Should().BeTrue(
            "{0} declares that it requires {1}; a reference to any other module is a requirement it does not declare. " +
            "Declare it in Modules, or reach the other module's data through a copy fed by its events. Violating types: {2}",
            module.DisplayName,
            module.RequiredModules.Count == 0 ? "no other module" : string.Join(", ", module.RequiredModules),
            string.Join(", ", result.FailingTypes?.Select(t => t.FullName) ?? []));
    }

    private static Assembly[] AssembliesOf(string prefix) =>
        [.. ServiceAssemblies.Where(a => BelongsTo(a.GetName().Name!, prefix))];

    private static bool BelongsTo(string assemblyName, string prefix) =>
        assemblyName == prefix || assemblyName.StartsWith(prefix + ".", StringComparison.Ordinal);
}
