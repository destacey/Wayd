namespace Wayd.Common.Application.Identity.Bootstrap;

/// <summary>Why first-run setup refused to create the first administrator.</summary>
/// <param name="Reason">The kind of refusal, which decides the response the caller gets.</param>
/// <param name="Message">A message fit to show the person completing setup. It never contains a token.</param>
public sealed record FirstRunSetupError(FirstRunSetupFailure Reason, string Message);

/// <summary>The kinds of refusal <see cref="IBootstrapTokenService.CompleteSetup"/> gives.</summary>
public enum FirstRunSetupFailure
{
    /// <summary>A user already exists, so setup is over.</summary>
    AlreadyCompleted,

    /// <summary>The token is not the setup token.</summary>
    InvalidToken,

    /// <summary>The setup token had expired, or none was active, so a new one has been written to the log.</summary>
    TokenReissued,

    /// <summary>The token was accepted but the account could not be created, such as for a weak password.</summary>
    InvalidAccount,

    /// <summary>The modules chosen cannot be on together, or one of them does not exist.</summary>
    InvalidModules,
}
