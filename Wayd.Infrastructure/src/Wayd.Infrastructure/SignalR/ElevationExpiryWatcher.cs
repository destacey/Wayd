using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NodaTime;

namespace Wayd.Infrastructure.SignalR;

/// <summary>
/// Takes people out of the private records they were watching live when their elevation runs out, which no event
/// announces.
/// </summary>
/// <remarks>
/// Runs on every instance, because each holds its own connections, so it also covers an elevation the user ended
/// through another instance. Requests need nothing from it: each one checks the elevation's end itself.
/// </remarks>
public sealed class ElevationExpiryWatcher(IServiceScopeFactory scopeFactory, TimeProvider timeProvider, ILogger<ElevationExpiryWatcher> logger) : BackgroundService
{
    internal static readonly TimeSpan Interval = TimeSpan.FromSeconds(15);

    // An elevation ended early is stamped before it is saved, so a pass can run between the two and miss it.
    private static readonly Duration _overlap = Duration.FromMinutes(1);

    private readonly IServiceScopeFactory _scopeFactory = scopeFactory;
    private readonly TimeProvider _timeProvider = timeProvider;
    private readonly ILogger<ElevationExpiryWatcher> _logger = logger;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, _timeProvider);
        var since = Now();

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            var now = Now();
            try
            {
                await Recheck(since - _overlap, now, stoppingToken);
                since = now;
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                // An exception escaping ExecuteAsync stops the host. The next pass starts from the same moment.
                _logger.LogError(ex, "Failed to check for elevations that have ended.");
            }
        }
    }

    /// <summary>
    /// Rechecks the users connected to this instance whose elevation ended after <paramref name="since"/>, up to
    /// <paramref name="now"/>. One that started then counts too: it replaced the user's previous one, whose end is
    /// no longer stored and whose areas it may not cover.
    /// </summary>
    internal async Task Recheck(Instant since, Instant now, CancellationToken cancellationToken)
    {
        var present = PresenceHub.PresentUsers();
        if (present.Count == 0)
            return;

        using var scope = _scopeFactory.CreateScope();
        var changed = await scope.ServiceProvider.GetRequiredService<WaydDbContext>().AccessElevations
            .Where(e => (e.EndsAt > since && e.EndsAt <= now) || (e.StartedAt > since && e.StartedAt <= now))
            .Select(e => e.UserId)
            .ToListAsync(cancellationToken);

        List<string> affected = [.. changed.Where(present.Contains)];
        if (affected.Count > 0)
            await scope.ServiceProvider.GetRequiredService<IRealtimeAccessRevoker>().RecheckUsers(affected, cancellationToken);
    }

    private Instant Now() => Instant.FromDateTimeOffset(_timeProvider.GetUtcNow());
}
