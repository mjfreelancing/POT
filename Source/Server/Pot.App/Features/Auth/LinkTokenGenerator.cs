using System.Security.Cryptography;
using System.Text;

namespace Pot.App.Features.Auth;

/// <summary>
/// Generates and hashes the single-use tokens carried in credential links.
/// </summary>
/// <remarks>
/// A token is produced with a cryptographically secure random number generator, at least 128 bits of entropy,
/// and is rendered URL-safe so it can travel in a query string. Only the SHA-256 hash is persisted, so a copy of
/// the database holds no working link.
/// </remarks>
public static class LinkTokenGenerator
{
    private const int TokenByteCount = 24;

    /// <summary>
    /// Creates a random URL-safe token with at least 128 bits of entropy.
    /// </summary>
    /// <returns>A URL-safe token.</returns>
    public static string Create()
    {
        var bytes = new byte[TokenByteCount];

        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(bytes);

        return ToBase64Url(bytes);
    }

    /// <summary>
    /// Hashes a link token so the stored value can never be used as the token itself.
    /// </summary>
    /// <param name="token">The token to hash.</param>
    /// <returns>The hexadecimal SHA-256 hash of the token.</returns>
    public static string GetHash(string token)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));

        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private static string ToBase64Url(byte[] bytes)
    {
        return Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }
}
