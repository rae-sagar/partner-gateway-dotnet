using System.Security.Cryptography;
using System.Text;

namespace Gateway.Infrastructure.Webhooks;

public sealed class WebhookVerifier(TimeProvider time)
{
    private const long MaxAgeSeconds = 300;

    public static string Sign(string secret, string timestamp, string body)
    {
        var key = Encoding.UTF8.GetBytes(secret);
        var message = Encoding.UTF8.GetBytes($"{timestamp}.{body}");
        return Convert.ToHexStringLower(HMACSHA256.HashData(key, message));
    }

    public bool IsValid(string secret, string? timestamp, string? signature, string body)
    {
        if (signature is null || !long.TryParse(timestamp, out var sentAt))
            return false;

        var now = time.GetUtcNow().ToUnixTimeSeconds();
        if (sentAt < now - MaxAgeSeconds || sentAt > now + MaxAgeSeconds)
            return false;

        var expected = Sign(secret, timestamp, body);

        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(signature));
    }
}
