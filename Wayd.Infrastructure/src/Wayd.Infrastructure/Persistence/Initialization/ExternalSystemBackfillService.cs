using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Wayd.Infrastructure.Persistence.Initialization;

/// <summary>
/// Runs the <see cref="ExternalSystemBackfill"/> once the host has started.
/// </summary>
/// <remarks>
/// Not part of database initialization, which runs before the host starts: the backfill raises the
/// <c>ExternalSystem*</c> events, which are delivered durably, and Wolverine refuses to publish until the host has
/// started, which fails the backfill's save. A host that only boots to be introspected skips it.
/// </remarks>
internal sealed class ExternalSystemBackfillService(
    IServiceScopeFactory scopeFactory,
    IHostApplicationLifetime lifetime,
    IConfiguration configuration) : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory = scopeFactory;
    private readonly IHostApplicationLifetime _lifetime = lifetime;
    private readonly IConfiguration _configuration = configuration;

    /// <summary>Waits for the host to start, then runs the backfill once. The backfill logs its own failures.</summary>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (HostIntrospection.SkipsDatabaseInitialization(_configuration))
            return;

        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using (_lifetime.ApplicationStarted.Register(() => started.TrySetResult()))
        await using (stoppingToken.Register(() => started.TrySetCanceled(stoppingToken)))
        {
            try
            {
                await started.Task;
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }

        await using var scope = _scopeFactory.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ExternalSystemBackfill>().Run(stoppingToken);
    }
}
