using System.Reflection;
using AwesomeAssertions;
using Wayd.Common.Application.Interfaces;
using Wayd.ProjectPortfolioManagement.Application;

namespace Wayd.ArchitectureTests.Sut;

/// <summary>
/// Holds PPM's commands to the delivery-leadership rule's entry condition: a command whose handler asks who
/// the caller is must also refuse a caller with no linked employee before the handler runs.
/// </summary>
/// <remarks>
/// A PPM handler takes <see cref="ICurrentPrincipal"/> to resolve a <c>PpmActor</c>, which throws when the
/// account has no employee. Without <see cref="IRequireLinkedEmployee"/> on the command, that throw reaches the
/// caller as a generic server error instead of the middleware's explanation.
/// </remarks>
public class PpmAuthorizationTests
{
    private static readonly Assembly ApplicationAssembly = typeof(IProjectPortfolioManagementDbContext).Assembly;

    [Fact]
    public void CommandsWhoseHandlersResolveTheCaller_ShouldRequireALinkedEmployee()
    {
        // Arrange
        var handlers = ApplicationAssembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false })
            .Where(t => t.GetConstructors().Any(c => c.GetParameters().Any(p => p.ParameterType == typeof(ICurrentPrincipal))))
            .SelectMany(t => t.GetInterfaces()
                .Where(i => i.IsGenericType)
                .Where(i => i.GetGenericTypeDefinition() == typeof(ICommandHandler<>)
                    || i.GetGenericTypeDefinition() == typeof(ICommandHandler<,>))
                .Select(i => (Handler: t, Command: i.GetGenericArguments()[0])))
            .ToList();

        // Act
        var unmarked = handlers
            .Where(h => !typeof(IRequireLinkedEmployee).IsAssignableFrom(h.Command))
            .Select(h => h.Command.FullName)
            .ToList();

        // Assert
        handlers.Should().NotBeEmpty("the scan must find PPM's actor-resolving command handlers to mean anything");
        unmarked.Should().BeEmpty(
            "a command whose handler resolves a PpmActor must implement IRequireLinkedEmployee, so a caller with no " +
            "linked employee is refused with an explanation rather than a server error");
    }
}
