using Microsoft.EntityFrameworkCore.Infrastructure;
using Wayd.Infrastructure.Persistence;

namespace Wayd.Infrastructure.Auth.Bootstrap;

/// <summary>
/// The database lock that serialises first-run setup across every instance of the API: issuing the setup token and
/// creating the first administrator each decide on "no user exists yet", which only holds while no one else can act
/// on it.
/// </summary>
internal static class FirstRunSetupLock
{
    /// <inheritdoc cref="TransactionLock.Acquire" />
    internal static Task Acquire(DatabaseFacade database, CancellationToken cancellationToken) =>
        TransactionLock.Acquire(database, "Wayd.FirstRunSetup", cancellationToken);
}
