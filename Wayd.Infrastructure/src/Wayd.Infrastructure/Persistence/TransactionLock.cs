using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Wayd.Infrastructure.Persistence;

/// <summary>
/// A named database lock that one transaction at a time holds, across every instance of the API, for a decision that
/// is only right while no one else can change what it was based on.
/// </summary>
internal static class TransactionLock
{
    // Waits up to 30 seconds for the holder to finish. sp_getapplock reports a timeout or deadlock in its return value
    // rather than raising an error, hence the THROW.
    private const string AcquireSql = """
        DECLARE @result int;
        EXEC @result = sp_getapplock @Resource = {0}, @LockMode = N'Exclusive', @LockOwner = N'Transaction', @LockTimeout = 30000;
        IF @result < 0 THROW 51000, N'A lock another request holds was not granted in time.', 1;
        """;

    /// <summary>
    /// Takes the lock for the open transaction, which releases it when it commits or rolls back. Does nothing on a
    /// provider with no transactions, where only one instance can exist.
    /// </summary>
    /// <exception cref="InvalidOperationException">No transaction is open.</exception>
    internal static async Task Acquire(DatabaseFacade database, string resource, CancellationToken cancellationToken)
    {
        if (!database.IsRelational())
            return;

        // A lock owned by the session would outlive a rolled-back transaction on a pooled connection.
        if (database.CurrentTransaction is null)
            throw new InvalidOperationException($"The {resource} lock is held for a transaction, and none is open.");

        await database.ExecuteSqlRawAsync(AcquireSql, [resource], cancellationToken);
    }
}
