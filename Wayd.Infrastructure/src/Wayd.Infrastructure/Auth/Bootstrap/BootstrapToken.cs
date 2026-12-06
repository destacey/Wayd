using NodaTime;

namespace Wayd.Infrastructure.Auth.Bootstrap;

/// <summary>
/// The generated first-run setup token, shared by every instance of the API. There is at most one row, and only while
/// the install has no users and no token is configured.
/// </summary>
public class BootstrapToken
{
    /// <summary>The key of the only row, so two instances issuing a token at once cannot both insert one.</summary>
    public const int SingletonId = 1;

    /// <summary>Always <see cref="SingletonId"/>.</summary>
    public int Id { get; set; }

    /// <summary>SHA-256 of the token, hex-encoded; the token itself is never stored.</summary>
    public string TokenHash { get; set; } = null!;

    /// <summary>When the token was issued and written to the log.</summary>
    public Instant CreatedAt { get; set; }

    /// <summary>When the token stops being accepted; the next setup attempt or start after it issues a new one.</summary>
    public Instant ExpiresAt { get; set; }
}
