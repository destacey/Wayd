namespace Wayd.Infrastructure.Auth.Bootstrap;

/// <summary>How first-run setup gets its token, bound from the <c>Bootstrap</c> configuration section.</summary>
public sealed class BootstrapSettings
{
    /// <summary>The configuration section these settings bind from.</summary>
    public const string SectionName = "Bootstrap";

    /// <summary>The fewest characters a configured <see cref="Token"/> may have.</summary>
    public const int MinimumTokenLength = 32;

    /// <summary>
    /// A setup token chosen by the operator, such as one an automated install generates and keeps in a secret store.
    /// When set, every instance accepts it, nothing is generated and it is never logged. Unset, the install generates
    /// a token and writes it to the log once.
    /// </summary>
    public string? Token { get; set; }

    /// <summary>How many hours a generated token is accepted for, from 1 to 720.</summary>
    public int TokenLifetimeHours { get; set; } = 24;

    /// <summary>
    /// The configured token without surrounding whitespace, which a secret mounted as a file often ends with; null
    /// when none is set.
    /// </summary>
    internal string? ConfiguredToken => string.IsNullOrWhiteSpace(Token) ? null : Token.Trim();

    /// <summary>Whether a configured token is long enough and the lifetime is in range.</summary>
    internal bool IsValid() =>
        (ConfiguredToken is null || ConfiguredToken.Length >= MinimumTokenLength)
        && TokenLifetimeHours is >= 1 and <= 720;
}
