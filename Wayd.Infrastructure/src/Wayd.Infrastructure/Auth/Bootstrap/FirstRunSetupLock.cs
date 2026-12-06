using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Wayd.Infrastructure.Auth.Bootstrap;

/// <summary>
/// The database lock that serialises first-run setup across every instance of the API: issuing the setup token and
/// creating the first administrator each decide on "no user exists yet", which only holds while no one else can act
/// on it.
/// </summary>
internal static class FirstRunSetupLock
{
    // Waits up to 30 seconds for another instance to finish. sp_getapplock reports a timeout or deadlock in its return
    // value rather than raising an error, hence the THROW.
    private const string AcquireSql = """
        DECLARE @result int;
        EXEC @result = sp_getapplock @Resource = N'Wayd.FirstRunSetup', @LockMode = N'Exclusive', @LockOwner = N'Transaction', @LockTimeout = 30000;
        IF @result < 0 THROW 51000, N'The first-run setup lock was not granted.', 1;
        """;

    /// <summary>
    /// Takes the lock for the open transaction, which releases it when it commits or rolls back. Does nothing on a
    /// provider with no transactions, where only one instance can exist.
    /// </summary>
    /// <exception cref="InvalidOperationException">No transaction is open.</exception>
    internal static async Task Acquire(DatabaseFacade database, CancellationToken cancellationToken)
    {
        if (!database.IsRelational())
            return;

        // A lock owned by the session would outlive a rolled-back transaction on a pooled connection.
        if (database.CurrentTransaction is null)
            throw new InvalidOperationException("The first-run setup lock is held for a transaction, and none is open.");

        await database.ExecuteSqlRawAsync(AcquireSql, cancellationToken);
    }
}
