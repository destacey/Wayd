using System.Reflection;
using AwesomeAssertions;
using Wayd.ArchitectureTests.Helpers;
using Wayd.Infrastructure.Persistence.Context;
using NetArchTest.Rules;

namespace Wayd.ArchitectureTests.Sut;

/// <summary>
/// Keeps the concrete DbContext in Infrastructure and the layers inside it on abstractions.
///
/// - Domain (Common.Domain included): persistence-ignorant; no EF Core, no DbContext, not even an interface
/// - Application: the <c>IXxxDbContext</c> interfaces only, never <c>WaydDbContext</c> or a DbContext class
/// - Integrations: never <c>WaydDbContext</c>
/// - Infrastructure: the only home of concrete DbContexts and entity configurations
/// - Common.Application: defines <c>IWaydDbContext</c> but implements no DbContext
/// </summary>
public class DatabaseContextTests
{
    #region Domain Layer Database Tests

    [Fact]
    public void DomainLayer_ShouldNotReferenceDbContext()
    {
        // Arrange
        var domainAssemblies = AssemblyHelper.GetDomainAssemblies();

        // Act
        var result = Types.InAssemblies(domainAssemblies)
            .ShouldNot()
            .HaveDependencyOn("Microsoft.EntityFrameworkCore.DbContext")
            .GetResult();

        // Assert
        result.IsSuccessful.Should().BeTrue(
            "Domain layer should not reference DbContext. Domain should be persistence-ignorant. Violating types: {0}",
            string.Join(", ", result.FailingTypes ?? []));
    }

    [Fact]
    public void DomainLayer_ShouldNotReferenceEntityFrameworkCore()
    {
        // Arrange
        var domainAssemblies = AssemblyHelper.GetDomainAssemblies();

        // Act
        var result = Types.InAssemblies(domainAssemblies)
            .ShouldNot()
            .HaveDependencyOn("Microsoft.EntityFrameworkCore")
            .GetResult();

        // Assert
        result.IsSuccessful.Should().BeTrue(
            "Domain layer should not reference Entity Framework Core. Domain should be persistence-ignorant. Violating types: {0}",
            string.Join(", ", result.FailingTypes ?? []));
    }

    [Fact]
    public void DomainLayer_ShouldNotReferenceIDbContext()
    {
        // Arrange
        var domainAssemblies = AssemblyHelper.GetDomainAssemblies();

        // Act
        var types = Types.InAssemblies(domainAssemblies)
            .GetTypes()
            .Where(t => t.GetProperties().Any(p => p.PropertyType.Name.Contains("DbContext")) ||
                       t.GetFields().Any(f => f.FieldType.Name.Contains("DbContext")) ||
                       t.GetConstructors().Any(c => c.GetParameters().Any(p => p.ParameterType.Name.Contains("DbContext"))))
            .ToList();

        // Assert
        types.Should().BeEmpty(
            "Domain layer should not reference any DbContext (even interfaces). Domain should be persistence-ignorant. Violating types: {0}",
            string.Join(", ", types.Select(t => t.FullName)));
    }

    #endregion

    #region Application Layer Database Tests

    [Fact]
    public void ApplicationLayer_ShouldNotReferenceConcreteDbContext()
    {
        // Arrange
        var applicationAssemblies = AssemblyHelper.GetApplicationAssemblies();

        // Act
        var result = Types.InAssemblies(applicationAssemblies)
            .ShouldNot()
            .HaveDependencyOn("Wayd.Infrastructure.Persistence.Context.WaydDbContext")
            .GetResult();

        // Assert
        result.IsSuccessful.Should().BeTrue(
            "Application layer should not reference concrete DbContext implementations. Use IWaydDbContext interface instead. Violating types: {0}",
            string.Join(", ", result.FailingTypes ?? []));
    }

    [Fact]
    public void ApplicationLayer_ShouldNotDirectlyInstantiateDbContext()
    {
        // Arrange
        var applicationAssemblies = AssemblyHelper.GetApplicationAssemblies();

        // Act
        var dbContextTypes = Types.InAssemblies(applicationAssemblies)
            .That()
            .HaveNameEndingWith("DbContext")
            .And()
            .DoNotHaveNameEndingWith("IDbContext")
            .And()
            .DoNotHaveNameEndingWith("IWaydDbContext")
            .And()
            .AreClasses()
            .GetTypes()
            .ToList();

        // Assert
        dbContextTypes.Should().BeEmpty(
            "Application layer should not contain concrete DbContext implementations. DbContext should only be in Infrastructure layer. Violating types: {0}",
            string.Join(", ", dbContextTypes.Select(t => t.FullName)));
    }

    [Fact]
    public void ApplicationLayer_ShouldInjectOnlyDbContextInterfaces()
    {
        // Arrange
        var applicationTypes = Types.InAssemblies(AssemblyHelper.GetApplicationAssemblies()).GetTypes().ToList();

        // Act
        var dbContextParameters = applicationTypes
            .SelectMany(t => t.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                .SelectMany(c => c.GetParameters())
                .Select(p => (Type: t, p.ParameterType)))
            .Where(x => x.ParameterType.Name.EndsWith("DbContext", StringComparison.Ordinal))
            .ToList();

        var concrete = dbContextParameters
            .Where(x => !x.ParameterType.IsInterface)
            .Select(x => $"{x.Type.FullName} -> {x.ParameterType.FullName}")
            .Distinct()
            .ToList();

        // Assert - an empty scan would pass the rule below whatever the handlers inject
        dbContextParameters.Should().NotBeEmpty(
            "Application handlers inject the IXxxDbContext interfaces; finding none means the scan no longer sees them");

        concrete.Should().BeEmpty(
            "Application types should inject an IXxxDbContext interface, never a DbContext class. Violations: {0}",
            string.Join(", ", concrete));
    }

    #endregion

    #region Infrastructure Layer Database Tests

    [Fact]
    public void InfrastructureLayer_ShouldContainDbContextImplementation()
    {
        // Arrange - typeof forces the assembly to load
        var assembly = typeof(WaydDbContext).Assembly;

        // Act
        var dbContextTypes = Types.InAssembly(assembly)
            .That()
            .HaveNameEndingWith("DbContext")
            .And()
            .AreClasses()
            .GetTypes()
            .ToList();

        // Assert
        dbContextTypes.Should().NotBeEmpty(
            "Infrastructure layer should contain DbContext implementation(s)");

        dbContextTypes.Should().Contain(t => t.Name == "WaydDbContext",
            "Infrastructure should contain the main WaydDbContext class");
    }

    [Fact]
    public void DbContextImplementation_ShouldBeInInfrastructureLayer()
    {
        // Arrange
        var allAssemblies = AppDomain.CurrentDomain.GetAssemblies()
            .Where(a => a.FullName != null &&
                        a.FullName.StartsWith("Wayd.") &&
                        !a.FullName.Contains("Test"))
            .ToArray();

        // Act
        var dbContextTypesOutsideInfra = Types.InAssemblies(allAssemblies)
            .That()
            .Inherit(typeof(object)) // Matches every class; starts the predicate chain
            .And()
            .HaveNameEndingWith("DbContext")
            .And()
            .DoNotResideInNamespace("Wayd.Infrastructure")
            .And()
            .AreClasses()
            .GetTypes()
            .Where(t => !t.IsInterface && !t.IsAbstract)
            .Where(t => t.Name.EndsWith("DbContext"))
            .ToList();

        // Assert
        dbContextTypesOutsideInfra.Should().BeEmpty(
            "All concrete DbContext implementations should be in the Infrastructure layer. Violating types: {0}",
            string.Join(", ", dbContextTypesOutsideInfra.Select(t => t.FullName)));
    }

    [Fact]
    public void EntityConfigurations_ShouldBeInInfrastructureLayer()
    {
        // Arrange
        var allAssemblies = AppDomain.CurrentDomain.GetAssemblies()
            .Where(a => a.FullName != null &&
                        a.FullName.StartsWith("Wayd.") &&
                        !a.FullName.Contains("Test"))
            .ToArray();

        // Act
        var entityConfigsOutsideInfra = Types.InAssemblies(allAssemblies)
            .That()
            .DoNotResideInNamespace("Wayd.Infrastructure")
            .And()
            .HaveNameEndingWith("Configuration")
            .And()
            .AreClasses()
            .GetTypes()
            .Where(t => t.GetInterfaces().Any(i =>
                i.IsGenericType &&
                i.GetGenericTypeDefinition().Name.Contains("IEntityTypeConfiguration")))
            .ToList();

        // Assert
        entityConfigsOutsideInfra.Should().BeEmpty(
            "All EF Core entity configurations should be in the Infrastructure layer. Violating types: {0}",
            string.Join(", ", entityConfigsOutsideInfra.Select(t => t.FullName)));
    }

    #endregion

    #region Integration Layer Database Tests

    [Fact]
    public void IntegrationLayer_ShouldNotReferenceConcreteDbContext()
    {
        // Arrange
        var integrationAssemblies = AssemblyHelper.GetIntegrationAssemblies();

        if (integrationAssemblies.Length == 0)
        {
            return;
        }

        // Act
        var result = Types.InAssemblies(integrationAssemblies)
            .ShouldNot()
            .HaveDependencyOn("Wayd.Infrastructure.Persistence.Context.WaydDbContext")
            .GetResult();

        // Assert
        result.IsSuccessful.Should().BeTrue(
            "Integration layer should not reference concrete DbContext implementations. Use IWaydDbContext interface if needed. Violating types: {0}",
            string.Join(", ", result.FailingTypes ?? []));
    }

    #endregion

    #region Common Layer Database Tests

    [Fact]
    public void CommonDomain_ShouldNotReferenceDbContext()
    {
        // Arrange - typeof forces the assembly to load
        var assembly = typeof(Wayd.Common.Domain.Events.DomainEvent).Assembly;

        // Act
        var result = Types.InAssembly(assembly)
            .ShouldNot()
            .HaveDependencyOn("Microsoft.EntityFrameworkCore")
            .GetResult();

        // Assert
        result.IsSuccessful.Should().BeTrue(
            "Wayd.Common.Domain should not reference Entity Framework Core. Violating types: {0}",
            string.Join(", ", result.FailingTypes ?? []));
    }

    [Fact]
    public void CommonApplication_CanDefineIDbContextInterface()
    {
        // Arrange - typeof forces the assembly to load
        var assembly = typeof(Wayd.Common.Application.Persistence.IWaydDbContext).Assembly;

        // Act
        var dbContextInterface = Types.InAssembly(assembly)
            .That()
            .HaveNameEndingWith("IWaydDbContext")
            .Or()
            .HaveNameEndingWith("IDbContext")
            .GetTypes()
            .Where(t => t.IsInterface)
            .ToList();

        // Assert
        dbContextInterface.Should().NotBeEmpty(
            "Wayd.Common.Application should define the IWaydDbContext interface for use by Application layers");
    }

    [Fact]
    public void CommonApplication_ShouldNotImplementDbContext()
    {
        // Arrange - typeof forces the assembly to load
        var assembly = typeof(Wayd.Common.Application.Persistence.IWaydDbContext).Assembly;

        // Act
        var dbContextImplementations = Types.InAssembly(assembly)
            .That()
            .HaveNameEndingWith("DbContext")
            .And()
            .AreClasses()
            .GetTypes()
            .Where(t => !t.IsInterface && !t.IsAbstract)
            .ToList();

        // Assert
        dbContextImplementations.Should().BeEmpty(
            "Wayd.Common.Application should only define DbContext interfaces, not implementations. Implementations belong in Infrastructure. Violating types: {0}",
            string.Join(", ", dbContextImplementations.Select(t => t.FullName)));
    }

    #endregion
}
