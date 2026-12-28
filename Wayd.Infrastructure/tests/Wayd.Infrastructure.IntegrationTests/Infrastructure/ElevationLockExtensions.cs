using Microsoft.EntityFrameworkCore;

namespace Wayd.Infrastructure.IntegrationTests.Infrastructure;

/// <summary>Tells a test when a change has reached the lock another connection holds.</summary>
internal static class ElevationLockExtensions
{
    /// <summary>Whether the change queues for the elevation lock, rather than finishing while another holds it.</summary>
    public static async Task<bool> WaitsForElevationLock(this SqlServerDbContextFixture fixture, Task change, CancellationToken cancellationToken)
    {
        await using var context = fixture.CreateContext();
        var deadline = DateTime.UtcNow.AddSeconds(20);
        while (!change.IsCompleted && DateTime.UtcNow < deadline)
        {
            var waiting = await context.Database
                .SqlQueryRaw<int>(
                    """
                    SELECT COUNT(*) AS [Value] FROM sys.dm_tran_locks
                    WHERE resource_type = N'APPLICATION' AND request_status = N'WAIT'
                      AND resource_description LIKE N'%Wayd.AccessElevations%'
                    """)
                .SingleAsync(cancellationToken);
            if (waiting > 0)
                return true;

            await Task.Delay(TimeSpan.FromMilliseconds(50), cancellationToken);
        }

        return false;
    }
}
