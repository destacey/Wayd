using System.Security.Cryptography;
using System.Text;

namespace Wayd.Infrastructure.Common.Services;

/// <summary>
/// Generates personal access tokens and hashes them for storage: a salted SHA-256 hash, plus the token's first
/// 8 characters as an identifier that locates its row. A single hash with no work factor suffices only because
/// the token is 256 random bits.
/// </summary>
public class TokenHashingService : ITokenHashingService
{
    private const int TokenBytesLength = 32; // 32 bytes = 256 bits of randomness
    private const int SaltBytesLength = 16; // 16 bytes = 128 bits salt
    private const int TokenIdentifierLength = 8;

    /// <summary>
    /// Generates a cryptographically secure random token.
    /// </summary>
    /// <returns>A URL-safe base64-encoded random token.</returns>
    public string GenerateToken()
    {
        byte[] tokenBytes = RandomNumberGenerator.GetBytes(TokenBytesLength);
        string tokenValue = Convert.ToBase64String(tokenBytes)
            .Replace("+", "-")
            .Replace("/", "_")
            .TrimEnd('='); // URL-safe base64

        return tokenValue;
    }

    /// <summary>
    /// Hashes a token for secure storage using SHA256 with a random salt.
    /// </summary>
    /// <param name="token">The plain text token to hash.</param>
    /// <returns>A tuple containing the token identifier (first 8 chars) and the hash with salt (format: {salt}:{hash}).</returns>
    public (string TokenIdentifier, string TokenHash) HashToken(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            throw new ArgumentException("Token cannot be null or empty.", nameof(token));
        }

        string tokenIdentifier = token.Length >= TokenIdentifierLength
            ? token.Substring(0, TokenIdentifierLength)
            : token;

        byte[] salt = RandomNumberGenerator.GetBytes(SaltBytesLength);

        byte[] hash = HashWithSalt(token, salt);

        string tokenHash = $"{Convert.ToBase64String(salt)}:{Convert.ToBase64String(hash)}";
        return (tokenIdentifier, tokenHash);
    }

    /// <summary>
    /// Verifies that a plain text token matches a stored hash.
    /// </summary>
    /// <param name="token">The plain text token to verify.</param>
    /// <param name="tokenIdentifier">The stored token identifier for quick validation.</param>
    /// <param name="hash">The stored hash to verify against (format: {salt}:{hash}).</param>
    /// <returns>True if the token matches the hash, false otherwise.</returns>
    public bool VerifyToken(string token, string tokenIdentifier, string hash)
    {
        if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(hash))
        {
            return false;
        }

        if (!token.StartsWith(tokenIdentifier, StringComparison.Ordinal))
        {
            return false;
        }

        try
        {
            string[] parts = hash.Split(':');
            if (parts.Length != 2)
            {
                return false;
            }

            byte[] salt = Convert.FromBase64String(parts[0]);
            byte[] storedHash = Convert.FromBase64String(parts[1]);

            byte[] computedHash = HashWithSalt(token, salt);

            return CryptographicOperations.FixedTimeEquals(storedHash, computedHash);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Hashes a token with a given salt using SHA256.
    /// </summary>
    private static byte[] HashWithSalt(string token, byte[] salt)
    {
        byte[] tokenBytes = Encoding.UTF8.GetBytes(token);

        byte[] saltedToken = new byte[salt.Length + tokenBytes.Length];
        Buffer.BlockCopy(salt, 0, saltedToken, 0, salt.Length);
        Buffer.BlockCopy(tokenBytes, 0, saltedToken, salt.Length, tokenBytes.Length);

        return SHA256.HashData(saltedToken);
    }
}
