using Wolverine;

namespace Wayd.Common.Application.Dispatching;

/// <summary>
/// <see cref="IDispatcher"/> implementation backed by Wolverine's <see cref="IMessageBus"/>. This is
/// the only place in the application that depends on Wolverine's dispatch surface; every other call
/// site goes through <see cref="IDispatcher"/>.
/// </summary>
/// <remarks>
/// Each <c>Send</c> overload calls <c>IMessageBus.InvokeAsync&lt;T&gt;(object, ...)</c>, passing the
/// command/query typed only as <see cref="object"/> — Wolverine routes on the concrete runtime type. The current
/// user id is stamped onto the outgoing envelope so it survives Wolverine's fresh-per-message DI scope
/// (see <c>UserIdentityMiddleware</c>); without it, sends originating outside an HTTP request
/// (Hangfire jobs) would lose audit attribution.
/// </remarks>
internal sealed class WolverineDispatcher(IMessageBus bus, ICurrentUser currentUser) : IDispatcher
{
    private readonly IMessageBus _bus = bus;
    private readonly ICurrentUser _currentUser = currentUser;

    /// <remarks>
    /// PublishAsync rather than InvokeAsync: the message is routed to its endpoint and the call returns.
    /// For a durable local queue that means the envelope is written inside the caller's transaction and
    /// picked up by a worker afterwards, so the work survives a crash between accepting and running it.
    /// <para>
    /// The token goes unused because Wolverine's PublishAsync has no overload that takes one. It stays on
    /// the signature so every dispatch method reads the same at the call site.
    /// </para>
    /// </remarks>
    public Task Publish(ICommand command, string? onBehalfOfUserId = null, CancellationToken cancellationToken = default)
    {
        var options = UserDeliveryOptions(onBehalfOfUserId);
        return options is null
            ? _bus.PublishAsync(command).AsTask()
            : _bus.PublishAsync(command, options).AsTask();
    }

    public Task<Result> Send(ICommand command, CancellationToken cancellationToken = default)
    {
        var options = UserDeliveryOptions();
        return options is null
            ? _bus.InvokeAsync<Result>(command, cancellationToken)
            : _bus.InvokeAsync<Result>(command, options, cancellationToken);
    }

    public Task<Result<TResponse>> Send<TResponse>(ICommand<TResponse> command, CancellationToken cancellationToken = default)
    {
        var options = UserDeliveryOptions();
        return options is null
            ? _bus.InvokeAsync<Result<TResponse>>(command, cancellationToken)
            : _bus.InvokeAsync<Result<TResponse>>(command, options, cancellationToken);
    }

    public Task<TResponse> Send<TResponse>(IQuery<TResponse> query, CancellationToken cancellationToken = default)
    {
        var options = UserDeliveryOptions();
        return options is null
            ? _bus.InvokeAsync<TResponse>(query, cancellationToken)
            : _bus.InvokeAsync<TResponse>(query, options, cancellationToken);
    }

    /// <summary>
    /// Builds <see cref="DeliveryOptions"/> carrying the current user id header when one is available,
    /// so the handler's fresh scope can restore it. <paramref name="onBehalfOfUserId"/>, when given, is
    /// stamped instead of the current user. Returns <c>null</c> when there is no user to carry, letting the
    /// caller use the overload without options.
    /// </summary>
    private DeliveryOptions? UserDeliveryOptions(string? onBehalfOfUserId = null)
    {
        // An explicit attribution wins, even in a system scope: a maintenance job republishing someone's
        // stalled import must attribute the records the run creates to that user, not to the job.
        if (!string.IsNullOrEmpty(onBehalfOfUserId))
        {
            var onBehalfOf = new DeliveryOptions();
            onBehalfOf.Headers[UserIdentityHeaders.UserId] = onBehalfOfUserId;
            return onBehalfOf;
        }

        // A handler scope with no HTTP context and no user header already resolves to ActorKind.System,
        // so a system id needs no header.
        if (_currentUser.Kind == ActorKind.System)
        {
            return null;
        }

        var userId = _currentUser.GetUserId();
        if (string.IsNullOrEmpty(userId))
        {
            return null;
        }

        var options = new DeliveryOptions();
        options.Headers[UserIdentityHeaders.UserId] = userId;
        return options;
    }
}
