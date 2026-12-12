using AwesomeAssertions;
using Wayd.ArchitectureTests.Helpers;
using NetArchTest.Rules;

namespace Wayd.ArchitectureTests.Sut;

/// <summary>
/// Enforces the Clean Architecture dependency flow: Domain ← Application ← Infrastructure ← Web.
///
/// Domain (Wayd.*.Domain): depends only on Wayd.Common and Wayd.Common.Domain.
///
/// Application (Wayd.*.Application): no Infrastructure, Web, or concrete integration package; only
/// Wayd.Integrations.Abstractions.
///
/// Common: Wayd.Common.Domain does not depend on Wayd.Common.Application; neither it nor
/// Wayd.Common.Application depends on Infrastructure.
///
/// Infrastructure: does not depend on Web.
///
/// Integrations (Wayd.Integrations.*): no Infrastructure, Web, or service Domain or Application project.
///
/// Service isolation: a service's Domain and Application projects depend on no other service's; shared
/// code belongs in the Wayd.Common layers.
///
/// Web may depend on every layer and is not tested here.
/// </summary>
public class CrossProjectDependencyTests
{
    #region Domain Layer Tests

    [Fact]
    public void DomainLayer_ShouldNotDependOnApplication()
    {
        // Arrange
        var domainAssemblies = Types.InAssemblies(AssemblyHelper.GetDomainAssemblies());

        // Act
        var result = domainAssemblies
            .ShouldNot()
            .HaveDependencyOnAny(AssemblyNames(AssemblyHelper.GetApplicationAssemblies()))
            .GetResult();

        // Assert
        result.IsSuccessful.Should().BeTrue(
            "Domain layer should not depend on Application layer. Violating types: {0}",
            string.Join(", ", result.FailingTypes ?? []));
    }

    [Fact]
    public void DomainLayer_ShouldNotDependOnInfrastructure()
    {
        // Arrange
        var domainAssemblies = Types.InAssemblies(AssemblyHelper.GetDomainAssemblies());

        // Act
        var result = domainAssemblies
            .ShouldNot()
            .HaveDependencyOn("Wayd.Infrastructure")
            .GetResult();

        // Assert
        result.IsSuccessful.Should().BeTrue(
            "Domain layer should not depend on Infrastructure layer. Violating types: {0}",
            string.Join(", ", result.FailingTypes ?? []));
    }

    [Fact]
    public void DomainLayer_ShouldNotDependOnWeb()
    {
        // Arrange
        var domainAssemblies = Types.InAssemblies(AssemblyHelper.GetDomainAssemblies());

        // Act
        var result = domainAssemblies
            .ShouldNot()
            .HaveDependencyOn("Wayd.Web")
            .GetResult();

        // Assert
        result.IsSuccessful.Should().BeTrue(
            "Domain layer should not depend on Web layer. Violating types: {0}",
            string.Join(", ", result.FailingTypes ?? []));
    }

    [Fact]
    public void DomainLayer_ShouldOnlyDependOnCommonLayers()
    {
        // Arrange
        var domainAssemblies = Types.InAssemblies(AssemblyHelper.GetDomainAssemblies());

        // Act - "Wayd.Integrations" is a prefix and includes Wayd.Integrations.Abstractions: a domain model
        // knows nothing of the systems it is synced with
        var result = domainAssemblies
            .ShouldNot()
            .HaveDependencyOnAny(
                "Wayd.Common.Application",
                "Wayd.Infrastructure",
                "Wayd.Integrations",
                "Wayd.Web")
            .GetResult();

        // Assert
        result.IsSuccessful.Should().BeTrue(
            "Domain projects should only depend on Wayd.Common and Wayd.Common.Domain (not Application/Infrastructure/Integrations/Web). Violating types: {0}",
            string.Join(", ", result.FailingTypes ?? []));
    }

    #endregion

    #region Application Layer Tests

    [Fact]
    public void ApplicationLayer_ShouldNotDependOnInfrastructure()
    {
        // Arrange
        var applicationAssemblies = Types.InAssemblies(AssemblyHelper.GetApplicationAssemblies());

        // Act
        var result = applicationAssemblies
            .ShouldNot()
            .HaveDependencyOn("Wayd.Infrastructure")
            .GetResult();

        // Assert
        result.IsSuccessful.Should().BeTrue(
            "Application layer should not depend on Infrastructure layer. Violating types: {0}",
            string.Join(", ", result.FailingTypes ?? []));
    }

    [Fact]
    public void ApplicationLayer_ShouldNotDependOnWeb()
    {
        // Arrange
        var applicationAssemblies = Types.InAssemblies(AssemblyHelper.GetApplicationAssemblies());

        // Act
        var result = applicationAssemblies
            .ShouldNot()
            .HaveDependencyOn("Wayd.Web")
            .GetResult();

        // Assert
        result.IsSuccessful.Should().BeTrue(
            "Application layer should not depend on Web layer. Violating types: {0}",
            string.Join(", ", result.FailingTypes ?? []));
    }

    [Fact]
    public void ApplicationLayer_ShouldNotDependOnConcreteIntegrations()
    {
        // Arrange - Wayd.Integrations.Abstractions, the contracts integrations implement (IWorkItemSource), is
        // allowed; a concrete integration package is not.
        var applicationAssemblies = Types.InAssemblies(AssemblyHelper.GetApplicationAssemblies());

        // Act
        var result = applicationAssemblies
            .ShouldNot()
            .HaveDependencyOnAny(
                "Wayd.Integrations.AzureDevOps",
                "Wayd.Integrations.AzureOpenAI",
                "Wayd.Integrations.MicrosoftGraph")
            .GetResult();

        // Assert
        result.IsSuccessful.Should().BeTrue(
            "Application layer should not depend on concrete Integration projects. Violating types: {0}",
            string.Join(", ", result.FailingTypes ?? []));
    }


    #endregion

    #region Infrastructure Layer Tests

    [Fact]
    public void InfrastructureLayer_ShouldNotDependOnWeb()
    {
        // Arrange
        var infrastructureAssemblies = AssemblyHelper.GetInfrastructureAssemblies();

        // Act
        var result = Types.InAssemblies(infrastructureAssemblies)
            .ShouldNot()
            .HaveDependencyOn("Wayd.Web")
            .GetResult();

        // Assert
        result.IsSuccessful.Should().BeTrue(
            "Infrastructure layer should not depend on Web layer. Violating types: {0}",
            string.Join(", ", result.FailingTypes ?? []));
    }

    #endregion

    #region Integration Layer Tests

    [Fact]
    public void IntegrationLayer_ShouldOnlyDependOnCommonLayers()
    {
        // Arrange
        var integrationAssemblies = AssemblyHelper.GetIntegrationAssemblies();

        // Act
        var result = Types.InAssemblies(integrationAssemblies)
            .ShouldNot()
            .HaveDependencyOnAny(
                "Wayd.Infrastructure",
                "Wayd.Web")
            .GetResult();

        // Assert
        result.IsSuccessful.Should().BeTrue(
            "Integration projects should only depend on Wayd.Common layers (not Infrastructure, Web, or Service layers). Violating types: {0}",
            string.Join(", ", result.FailingTypes ?? []));
    }

    [Fact]
    public void IntegrationLayer_ShouldNotDependOnServiceDomains()
    {
        // Arrange
        var integrationAssemblies = AssemblyHelper.GetIntegrationAssemblies();
        var serviceDomains = AssemblyHelper.GetServiceDomainAssemblies();
        var failures = new List<string>();

        foreach (var integrationAssembly in integrationAssemblies)
        {
            var serviceDomainNames = serviceDomains
                .Select(a => a.GetName().Name!)
                .ToArray();

            if (serviceDomainNames.Length == 0) continue;

            var types = Types.InAssembly(integrationAssembly);
            var result = types
                .ShouldNot()
                .HaveDependencyOnAny(serviceDomainNames)
                .GetResult();

            if (!result.IsSuccessful)
            {
                var violatingTypes = string.Join(", ", result.FailingTypes ?? []);
                failures.Add($"{integrationAssembly.GetName().Name} -> {violatingTypes}");
            }
        }

        failures.Should().BeEmpty(
            "Integration projects should not depend on service Domain projects. Violations: {0}",
            string.Join("; ", failures));
    }

    [Fact]
    public void IntegrationLayer_ShouldNotDependOnServiceApplications()
    {
        // Arrange
        var integrationAssemblies = AssemblyHelper.GetIntegrationAssemblies();
        var serviceApplications = AssemblyHelper.GetServiceApplicationAssemblies();
        var failures = new List<string>();

        foreach (var integrationAssembly in integrationAssemblies)
        {
            var serviceApplicationNames = serviceApplications
                .Select(a => a.GetName().Name!)
                .ToArray();

            if (serviceApplicationNames.Length == 0) continue;

            var types = Types.InAssembly(integrationAssembly);
            var result = types
                .ShouldNot()
                .HaveDependencyOnAny(serviceApplicationNames)
                .GetResult();

            if (!result.IsSuccessful)
            {
                var violatingTypes = string.Join(", ", result.FailingTypes ?? []);
                failures.Add($"{integrationAssembly.GetName().Name} -> {violatingTypes}");
            }
        }

        failures.Should().BeEmpty(
            "Integration projects should not depend on service Application projects. Violations: {0}",
            string.Join("; ", failures));
    }

    #endregion

    #region Common Layer Tests

    [Fact]
    public void CommonDomain_ShouldNotDependOnCommonApplication()
    {
        // Arrange
        var assembly = typeof(Wayd.Common.Domain.Events.DomainEvent).Assembly;
        var types = Types.InAssembly(assembly);

        // Act
        var result = types
            .ShouldNot()
            .HaveDependencyOn("Wayd.Common.Application")
            .GetResult();

        // Assert
        result.IsSuccessful.Should().BeTrue(
            "Wayd.Common.Domain should not depend on Wayd.Common.Application. Violating types: {0}",
            string.Join(", ", result.FailingTypes ?? []));
    }

    [Fact]
    public void CommonDomain_ShouldNotDependOnInfrastructure()
    {
        // Arrange
        var assembly = typeof(Wayd.Common.Domain.Events.DomainEvent).Assembly;
        var types = Types.InAssembly(assembly);

        // Act
        var result = types
            .ShouldNot()
            .HaveDependencyOn("Wayd.Infrastructure")
            .GetResult();

        // Assert
        result.IsSuccessful.Should().BeTrue(
            "Wayd.Common.Domain should not depend on Infrastructure. Violating types: {0}",
            string.Join(", ", result.FailingTypes ?? []));
    }

    [Fact]
    public void CommonApplication_ShouldNotDependOnInfrastructure()
    {
        // Arrange
        var assembly = typeof(Wayd.Common.Application.Persistence.IWaydDbContext).Assembly;
        var types = Types.InAssembly(assembly);

        // Act
        var result = types
            .ShouldNot()
            .HaveDependencyOn("Wayd.Infrastructure")
            .GetResult();

        // Assert
        result.IsSuccessful.Should().BeTrue(
            "Wayd.Common.Application should not depend on Infrastructure. Violating types: {0}",
            string.Join(", ", result.FailingTypes ?? []));
    }

    #endregion

    #region Service Isolation Tests

    [Fact]
    public void ServiceDomains_ShouldNotDependOnOtherServiceDomains()
    {
        var allServiceDomains = AssemblyHelper.GetServiceDomainAssemblies();
        var failures = new List<string>();

        foreach (var serviceDomain in allServiceDomains)
        {
            var otherServiceDomainNames = allServiceDomains
                .Where(s => s != serviceDomain)
                .Select(a => a.GetName().Name!)
                .ToArray();

            if (otherServiceDomainNames.Length == 0) continue;

            var types = Types.InAssembly(serviceDomain);
            var result = types
                .ShouldNot()
                .HaveDependencyOnAny(otherServiceDomainNames)
                .GetResult();

            if (!result.IsSuccessful)
            {
                var violatingTypes = string.Join(", ", result.FailingTypes ?? []);
                failures.Add($"{serviceDomain.GetName().Name} -> {violatingTypes}");
            }
        }

        failures.Should().BeEmpty(
            "Service Domain projects should not depend on other service Domain projects. Violations: {0}",
            string.Join("; ", failures));
    }

    [Fact]
    public void ServiceApplications_ShouldNotDependOnOtherServiceApplications()
    {
        // Exempt edges, by application project, each awaiting a refactor. Do not grow it.
        var ignoredDependencies = new Dictionary<string, string[]>();

        var allServiceApplications = AssemblyHelper.GetServiceApplicationAssemblies();
        var failures = new List<string>();

        foreach (var serviceApplication in allServiceApplications)
        {
            var serviceApplicationName = serviceApplication.GetName().Name!;

            var otherServiceApplicationNames = allServiceApplications
                .Where(s => s != serviceApplication)
                .Select(a => a.GetName().Name!)
                .ToList();

            if (ignoredDependencies.TryGetValue(serviceApplicationName, out var ignoredApps))
            {
                otherServiceApplicationNames = otherServiceApplicationNames
                    .Where(name => !ignoredApps.Contains(name))
                    .ToList();
            }

            if (otherServiceApplicationNames.Count == 0) continue;

            var types = Types.InAssembly(serviceApplication);
            var result = types
                .ShouldNot()
                .HaveDependencyOnAny(otherServiceApplicationNames.ToArray())
                .GetResult();

            if (!result.IsSuccessful)
            {
                var violatingTypes = string.Join(", ", result.FailingTypes ?? []);
                failures.Add($"{serviceApplicationName} -> {violatingTypes}");
            }
        }

        failures.Should().BeEmpty(
            "Service Application projects should not depend on other service Application projects. Violations: {0}",
            string.Join("; ", failures));
    }

    [Fact]
    public void ServiceApplications_ShouldNotDependOnOtherServiceDomains()
    {
        var allServiceApplications = AssemblyHelper.GetServiceApplicationAssemblies();
        var allServiceDomains = AssemblyHelper.GetServiceDomainAssemblies();
        var failures = new List<string>();

        foreach (var serviceApplication in allServiceApplications)
        {
            var applicationName = serviceApplication.GetName().Name!;
            var serviceName = applicationName.Replace(".Application", "");
            var ownDomainName = serviceName + ".Domain";

            var otherServiceDomainNames = allServiceDomains
                .Select(a => a.GetName().Name!)
                .Where(s => s != ownDomainName)
                .ToArray();

            if (otherServiceDomainNames.Length == 0) continue;

            var types = Types.InAssembly(serviceApplication);
            var result = types
                .ShouldNot()
                .HaveDependencyOnAny(otherServiceDomainNames)
                .GetResult();

            if (!result.IsSuccessful)
            {
                var violatingTypes = string.Join(", ", result.FailingTypes ?? []);
                failures.Add($"{applicationName} depends on other service domains -> {violatingTypes}");
            }
        }

        failures.Should().BeEmpty(
            "Service Application projects should only depend on their own Domain project, not other service Domain projects. This test identifies the Organization.Domain cross-cutting dependency issue that needs to be resolved. Violations: {0}",
            string.Join("; ", failures));
    }

    #endregion

    /// <summary>
    /// The names of the given assemblies, which are also their root namespaces.
    /// </summary>
    /// <remarks>
    /// NetArchTest matches a dependency by namespace prefix and has no wildcards: <c>"*.Application"</c>
    /// matches nothing, so a rule written with it passes whatever the code depends on.
    /// </remarks>
    private static string[] AssemblyNames(System.Reflection.Assembly[] assemblies) =>
        assemblies.Select(a => a.GetName().Name!).ToArray();
}
