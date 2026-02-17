using System.Security.Cryptography;
using System.Text;

namespace OvensHug.Services;

/// <summary>
/// Service for generating signed URLs for private Cloudflare R2 images.
/// </summary>
public interface IImageSigningService
{
    /// <summary>
    /// Generates a signed token for an image object key.
    /// </summary>
    /// <param name="objectKey">The R2 object key (e.g., "products/123/main.webp").</param>
    /// <param name="ttlMinutes">Time-to-live in minutes (default: 10).</param>
    /// <returns>Token in format "{exp}.{base64url-signature}".</returns>
    string SignImageToken(string objectKey, int ttlMinutes = 10);

    /// <summary>
    /// Generates a full signed URL for an image object key.
    /// </summary>
    /// <param name="objectKey">The R2 object key, or null/empty.</param>
    /// <param name="ttlMinutes">Time-to-live in minutes (default: 10).</param>
    /// <returns>Full signed URL, or null if objectKey is null/empty.</returns>
    string? GetSignedImageUrl(string? objectKey, int ttlMinutes = 10);
}

/// <summary>
/// Implementation of <see cref="IImageSigningService"/> using HMACSHA256.
/// </summary>
public class ImageSigningService : IImageSigningService
{
    private readonly byte[] _secretKey;
    private readonly string _baseUrl;

    /// <summary>
    /// Initializes a new instance of the <see cref="ImageSigningService"/> class.
    /// </summary>
    /// <param name="configuration">Application configuration.</param>
    /// <exception cref="ArgumentException">Thrown when ImageSigning:Secret is not configured.</exception>
    public ImageSigningService(IConfiguration configuration)
    {
        var secret = configuration["ImageSigning:Secret"];
        if (string.IsNullOrEmpty(secret))
        {
            throw new ArgumentException("ImageSigning:Secret is not configured.");
        }

        _secretKey = Encoding.UTF8.GetBytes(secret);
        _baseUrl = configuration["ImageSigning:BaseUrl"] ?? "https://images.ovenshugkw.com";
    }

    /// <inheritdoc />
    public string SignImageToken(string objectKey, int ttlMinutes = 10)
    {
        if (string.IsNullOrEmpty(objectKey))
        {
            throw new ArgumentException("Object key cannot be null or empty.", nameof(objectKey));
        }

        var exp = DateTimeOffset.UtcNow.AddMinutes(ttlMinutes).ToUnixTimeSeconds();
        var message = $"{objectKey}.{exp}";

        using var hmac = new HMACSHA256(_secretKey);
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(message));
        var sig = Base64UrlEncode(hash);

        return $"{exp}.{sig}";
    }

    /// <inheritdoc />
    public string? GetSignedImageUrl(string? objectKey, int ttlMinutes = 10)
    {
        if (string.IsNullOrEmpty(objectKey))
        {
            return null;
        }

        var token = SignImageToken(objectKey, ttlMinutes);
        var encodedKey = Uri.EscapeDataString(objectKey);

        return $"{_baseUrl}/i/{encodedKey}?t={token}";
    }

    /// <summary>
    /// Encodes bytes to base64url format (RFC 4648).
    /// </summary>
    private static string Base64UrlEncode(byte[] input)
    {
        return Convert.ToBase64String(input)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
    }
}
