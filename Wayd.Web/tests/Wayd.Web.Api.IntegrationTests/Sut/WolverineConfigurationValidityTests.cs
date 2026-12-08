using Microsoft.Extensions.DependencyInjection;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Domain.Events.Discussions;
using Wayd.Common.Domain.Events.Organization;
using Wayd.Infrastructure.Messaging;
using Wayd.Web.Api.IntegrationTests.Infrastructure;
using Wolverine.Runtime;
using Wolverine.Runtime.Handlers;

namespace Wayd.Web.Api.IntegrationTests.Sut;

/// <summary>
/// Boots the real host so Wolverine fully initializes — handler discovery and runtime code generation
/// for every discovered handler chain. This is the regression guard for the class of failure a plain
/// <c>dotnet build</c> and the unit-test suite miss entirely (they never boot the host): e.g. a missing
/// runtime code generator (the WolverineFx.RuntimeCompilation dependency), a handler with an
/// unresolvable dependency, or an ambiguous route. If Wolverine cannot build its runtime, resolving
/// <see cref="IWolverineRuntime"/> throws and this test fails.
/// </summary>
[Collection(InMemoryApiTestCollection.Name)]
public sealed class WolverineConfigurationValidityTests(WaydApiFactory factory)
{
    private readonly WaydApiFactory _factory = factory;

    [Fact]
    public void Host_StartsAndWolverineRuntimeResolves()
    {
        // Arrange - creating the client forces the host (and thus Wolverine) to fully start.
        _ = _factory.CreateClient();

        // Act - resolving the Wolverine runtime forces full initialization (discovery + codegen).
        var runtime = _factory.Services.GetRequiredService<IWolverineRuntime>();

        // Assert
        Assert.NotNull(runtime);
    }

    [Fact]
    public void MessageTypesWithSeveralHandlers_AreAllDeliveredDurably()
    {
        // Arrange - under MultipleHandlerBehavior.Separated each handler type is its own chain, and
        // InvokeAsync (the inline event path) runs only one of them, so a message type with several
        // handlers must be routed through the outbox to reach them all.
        _ = _factory.CreateClient();
        var runtime = (WolverineRuntime)_factory.Services.GetRequiredService<IWolverineRuntime>();

        // Act
        var sharedMessageTypes = HandledChains(runtime)
            .GroupBy(c => c.MessageType)
            .Where(g => g.SelectMany(c => c.Handlers).Select(h => h.HandlerType).Distinct().Count() > 1)
            .Select(g => g.Key)
            .ToList();

        // Assert
        Assert.NotEmpty(sharedMessageTypes);
        var inline = sharedMessageTypes.Where(t => !DurableEventRoutes.IsDurableMessageType(t)).Select(t => t.FullName);
        Assert.Empty(inline);
    }

    [Fact]
    public void QueuesNamedForAnEventType_AreForwardedForExactlyTheEventsWithSeveralHandlers()
    {
        // Arrange - an event that gains a second handler stops being handled on the queue named for its type,
        // so envelopes stored for that queue need the forwarding; an event with one handler is still handled
        // there, and forwarding would replace its handler.
        _ = _factory.CreateClient();
        var runtime = (WolverineRuntime)_factory.Services.GetRequiredService<IWolverineRuntime>();

        // Act
        var sharedMessageTypes = HandledChains(runtime)
            .GroupBy(c => c.MessageType)
            .Where(g => g.SelectMany(c => c.Handlers).Select(h => h.HandlerType).Distinct().Count() > 1)
            .Select(g => g.Key.FullName)
            .Order()
            .ToList();

        // Assert
        Assert.Equal(sharedMessageTypes, TypeNamedQueueForwarding.EventTypes.Select(t => t.FullName).Order());
    }

    [Fact]
    public void SeparatedHandlerChains_OfDurableEvents_EachCarryTheFailurePolicy()
    {
        // Arrange - every module's handler of a durable event retries and dead-letters on its own, so the
        // policy must reach each separated chain, not only the root chain Separated leaves empty.
        _ = _factory.CreateClient();
        var runtime = (WolverineRuntime)_factory.Services.GetRequiredService<IWolverineRuntime>();

        // Act
        var durableChains = HandledChains(runtime)
            .Where(c => DurableEventRoutes.IsDurableMessageType(c.MessageType))
            .ToList();

        // Assert - three retry-with-cooldown slots plus the dead-letter slot, once per chain.
        Assert.Equal(3, durableChains.Count(c => c.MessageType == typeof(DiscussionMessagePostedEvent)));
        Assert.Equal(5, durableChains.Count(c => c.MessageType == typeof(TeamDeactivatedEvent)));
        Assert.All(durableChains, c =>
        {
            var rule = Assert.Single(c.Failures);
            Assert.Equal(4, rule.Count());
        });
    }

    /// <summary>The chains that run at least one handler, including each separated per-handler chain.</summary>
    private static IEnumerable<HandlerChain> HandledChains(WolverineRuntime runtime) =>
        runtime.Handlers.Chains
            .SelectMany(root => root.ByEndpoint.Prepend(root))
            .Where(c => c.Handlers.Count > 0);

    [Fact]
    public void Dispatcher_ResolvesFromRequestScope()
    {
        // Arrange
        _ = _factory.CreateClient();

        // Act - the dispatch seam every call site depends on must resolve from a request scope
        // (IDispatcher is scoped, matching how controllers/jobs consume it).
        using var scope = _factory.Services.CreateScope();
        var dispatcher = scope.ServiceProvider.GetService<IDispatcher>();

        // Assert
        Assert.NotNull(dispatcher);
    }
}
