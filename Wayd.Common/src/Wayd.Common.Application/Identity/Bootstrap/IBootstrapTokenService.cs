using Wayd.Common.Application.Identity.Users;

namespace Wayd.Common.Application.Identity.Bootstrap;

/// <summary>
/// First-run setup: creates the first administrator of an install with no users, in exchange for the setup token.
/// </summary>
/// <remarks>
/// The token is either the operator's (<c>Bootstrap:Token</c>) or one the install generated and wrote to the log once.
/// A generated token is held in the database only as a hash, so every instance of the API accepts the same token and
/// a restart does not replace it. Whether setup is still open is answered by the database having no users.
/// </remarks>
public interface IBootstrapTokenService
{
    /// <summary>
    /// Creates the first administrator if <paramref name="token"/> is the setup token and no user exists yet,
    /// consuming a generated token in the same transaction. Concurrent calls, on any instance, create at most one.
    /// </summary>
    /// <param name="modules">
    /// The keys of the modules to turn on, every other module being turned off, in the same transaction; null leaves
    /// each module in the state it declares for a new instance. Refused when the modules cannot be on together.
    /// </param>
    /// <returns>The new administrator's user id, or why setup was refused.</returns>
    Task<Result<string, FirstRunSetupError>> CompleteSetup(string token, CreateUserCommand command, IReadOnlyCollection<string>? modules, CancellationToken cancellationToken);
}
