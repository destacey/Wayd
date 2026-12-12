using System.Reflection;
using AwesomeAssertions;
using Wayd.ArchitectureTests.Helpers;
using Wayd.Common.Application.Dispatching;
using Wayd.Common.Application.Identity.Users;
using Wayd.Common.Application.Interfaces;
using Wayd.Infrastructure.Common.Services;
using Wayd.Infrastructure.Identity;
using Wayd.Integrations.Abstractions;

namespace Wayd.ArchitectureTests.Sut;

/// <summary>
/// Enforces the one-way dependency flow between the application tiers.
/// </summary>
/// <remarks>
/// <code>
/// saga  →  handlers  →  service  →  DbContext / domain
/// </code>
/// A saga may dispatch handlers. A handler may inject several services. A service may reach the
/// database, the domain, and framework primitives — a clock, the current user, a cache — and nothing
/// else. Both prohibitions below keep this a tree: once a service can reach a peer or the dispatcher,
/// a cycle among services becomes constructible.
/// </remarks>
public class ServiceLayeringTests
{
    private static readonly Type[] ServiceMarkers = [typeof(IScopedService), typeof(ITransientService)];

    /// <summary>
    /// Abstractions that carry a service marker but are framework primitives, not peers.
    /// </summary>
    /// <remarks>
    /// The markers do double duty in this codebase: they drive DI registration, so a clock and a
    /// factory wear one just to be registered. Depending on these is explicitly allowed — they hold no
    /// business rules, so they cannot take part in the cycles the peer rule exists to prevent.
    /// <para>
    /// Keep these as types, not names: a name would exempt any same-named interface in any namespace, and
    /// one for a deleted type would match nothing silently, where a <c>typeof</c> fails to compile.
    /// </para>
    /// </remarks>
    private static readonly Type[] AllowedPrimitives =
    [
        typeof(IDateTimeProvider),
        typeof(IUserService),
        typeof(ICurrentUser),
    ];

    /// <summary>
    /// Narrow seams over persistence, which the tier rule already permits a service to reach.
    /// </summary>
    /// <remarks>
    /// Do not fold these into <see cref="AllowedPrimitives"/>; they are exempt for a different reason. A
    /// primitive holds no state a cycle could run through, while a store is the database by another name,
    /// there so a write path can be tested without a full <c>WaydDbContext</c>.
    /// </remarks>
    private static readonly Type[] AllowedPersistenceSeams =
    [
        typeof(IUserIdentityStore),
    ];

    /// <summary>
    /// Real violations awaiting a fix, kept as a shrinking list. Fixing either changes identity and
    /// authentication behaviour.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <c>UserService</c> dispatches <c>GetEmployeeByEmailQuery</c> to resolve an employee id, which the
    /// tiering says belongs to a saga or to the handler above it. <c>RoleService</c> asks
    /// <c>IOidcProviderDefaultRoleChecker</c> whether a role is still referenced before deleting it — a
    /// business rule, and so a genuine peer edge rather than a primitive.
    /// </para>
    /// <para>
    /// The list is asserted to be exact: fixing one without removing it here fails, and so does adding
    /// a new violation. Neither can pass quietly.
    /// </para>
    /// </remarks>
    private static readonly string[] KnownViolations =
    [
        "Wayd.Infrastructure.Identity.RoleService depends on Wayd.Common.Application.Identity.Roles.IOidcProviderDefaultRoleChecker",
        "Wayd.Infrastructure.Identity.UserService",
    ];

    /// <summary>
    /// Every concrete service: a class implementing one of the marker interfaces.
    /// </summary>
    private static List<Type> GetServiceImplementations()
    {
        var assemblies = AssemblyHelper.GetApplicationAssemblies()
            .Concat(AssemblyHelper.GetInfrastructureAssemblies())
            .Distinct()
            .ToArray();

        return assemblies
            .SelectMany(a => a.GetTypes())
            .Where(t => t.IsClass && !t.IsAbstract)
            .Where(t => ServiceMarkers.Any(m => m.IsAssignableFrom(t)))
            // A saga is the tier above and exists to dispatch; ISaga extends ITransientService only so
            // the DI scan finds it.
            .Where(t => !typeof(ISaga).IsAssignableFrom(t))
            .ToList();
    }

    private static IEnumerable<Type> DependenciesOf(Type type) =>
        type.GetConstructors()
            .SelectMany(c => c.GetParameters().Select(p => p.ParameterType))
            .Concat(type
                .GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
                .Select(f => f.FieldType));

    [Fact]
    public void Services_ShouldNotDependOnOtherServices()
    {
        // Arrange
        var services = GetServiceImplementations();
        var violations = new List<string>();

        // Act
        foreach (var service in services)
        {
            // The marker sits on the service interface, so an injected peer is caught whether it comes
            // in as its abstraction (the normal case) or as a concrete type.
            var peers = DependenciesOf(service)
                .Distinct()
                .Where(d => d != service && !ServiceMarkers.Contains(d))
                .Where(d => !AllowedPrimitives.Contains(d))
                .Where(d => !AllowedPersistenceSeams.Contains(d))
                // An internal abstraction is reachable only from its own assembly, so it cannot be a shared
                // edge between modules (the Auth.Local seams are internal for this reason).
                .Where(d => d.IsPublic)
                .Where(d => ServiceMarkers.Any(m => m.IsAssignableFrom(d)));

            violations.AddRange(peers.Select(peer => $"{service.FullName} depends on {peer.FullName}"));
        }

        // Assert
        violations.Should().BeEquivalentTo(
            KnownViolations.Where(v => v.Contains(" depends on ")),
            "a service must not depend on another service — that is how cycles form. Move the shared " +
            "work down into the domain, or up into the handler that needs both. Anything new here is a " +
            "regression; anything missing is fixed and should be removed from KnownViolations.");
    }

    /// <summary>
    /// Every exemption still exempts something.
    /// </summary>
    /// <remarks>
    /// A <c>typeof</c> catches a deleted type; this catches one that still exists but is no longer injected
    /// into any service, which compiles, matches nothing, and widens the rule for a dependency nobody has.
    /// Only services count: a type injected into a middleware or a DbContext needs no exemption.
    /// </remarks>
    [Fact]
    public void EveryExemption_IsStillInjectedSomewhere()
    {
        // Arrange
        var services = GetServiceImplementations();
        var injected = services.SelectMany(DependenciesOf).Distinct().ToHashSet();

        // Act
        var unused = AllowedPrimitives
            .Concat(AllowedPersistenceSeams)
            .Where(t => !injected.Contains(t))
            .Select(t => t.Name)
            .ToList();

        // Assert
        unused.Should().BeEmpty(
            "an exemption for a dependency nothing has widens the rule for nothing. Remove the entry, " +
            "or if the type is genuinely coming back, say so here. Unused: {0}",
            string.Join(", ", unused));
    }

    [Fact]
    public void Services_ShouldNotDependOnTheDispatcher()
    {
        // Arrange
        var services = GetServiceImplementations();
        var violations = new List<string>();

        // Act
        foreach (var service in services)
        {
            if (DependenciesOf(service).Any(d => d == typeof(IDispatcher)))
            {
                violations.Add(service.FullName!);
            }
        }

        // Assert
        violations.Should().BeEquivalentTo(
            KnownViolations.Where(v => !v.Contains(" depends on ")),
            "a service must not dispatch — that inverts the tiering and lets a service re-enter the " +
            "handlers above it. Orchestration across handlers belongs in a saga. Anything new here is a " +
            "regression; anything missing is fixed and should be removed from KnownViolations.");
    }

}
