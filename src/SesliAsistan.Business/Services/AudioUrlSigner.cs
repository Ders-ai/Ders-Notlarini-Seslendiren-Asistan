using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using SesliAsistan.Business.Interfaces;
using SesliAsistan.Business.Options;

namespace SesliAsistan.Business.Services;

/// <summary>
/// FG-3: Ses dosyası bağlantısını HMAC-SHA256 ile imzalar. Bağlantı yalnızca ses kimliği ve bitiş zamanı
/// için geçerlidir; kimliği değiştirilen veya süresi dolan bağlantı reddedilir. Anahtar JWT gizli anahtarından
/// ayrı bir amaçla türetilir, böylece imza JWT ile karıştırılamaz.
/// </summary>
public class AudioUrlSigner : IAudioUrlSigner
{
    /// <summary>Bağlantının geçerlilik süresi. Oynatıcı her dinlemede yeni bağlantı alır.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromHours(6);

    private readonly byte[] _key;

    public AudioUrlSigner(IOptions<JwtOptions> jwt)
    {
        var secret = jwt.Value.Secret;
        if (string.IsNullOrWhiteSpace(secret))
            throw new InvalidOperationException("Jwt:Secret yapılandırması eksik.");

        _key = SHA256.HashData(Encoding.UTF8.GetBytes("sesli-asistan:audio-url:" + secret));
    }

    public string CreateUrl(Guid audioId, DateTimeOffset? now = null)
    {
        var expires = (now ?? DateTimeOffset.UtcNow).Add(Lifetime).ToUnixTimeSeconds();
        return $"/api/v1/audio/{audioId}?expires={expires}&sig={Sign(audioId, expires)}";
    }

    public bool IsValid(Guid audioId, long expiresUnixSeconds, string? signature, DateTimeOffset? now = null)
    {
        if (string.IsNullOrWhiteSpace(signature)) return false;
        if (expiresUnixSeconds < (now ?? DateTimeOffset.UtcNow).ToUnixTimeSeconds()) return false;

        var expected = Encoding.ASCII.GetBytes(Sign(audioId, expiresUnixSeconds));
        var actual = Encoding.ASCII.GetBytes(signature.Trim().ToLowerInvariant());
        return CryptographicOperations.FixedTimeEquals(expected, actual);
    }

    public string CreateFileUrl(string storageKey, DateTimeOffset? now = null)
    {
        var expires = (now ?? DateTimeOffset.UtcNow).Add(Lifetime).ToUnixTimeSeconds();
        return $"/api/v1/audio/files?key={Uri.EscapeDataString(storageKey)}&expires={expires}&sig={SignPayload($"file:{storageKey}.{expires}")}";
    }

    public bool IsValidFile(string storageKey, long expiresUnixSeconds, string? signature, DateTimeOffset? now = null)
    {
        if (string.IsNullOrWhiteSpace(storageKey) || string.IsNullOrWhiteSpace(signature)) return false;
        if (expiresUnixSeconds < (now ?? DateTimeOffset.UtcNow).ToUnixTimeSeconds()) return false;

        var expected = Encoding.ASCII.GetBytes(SignPayload($"file:{storageKey}.{expiresUnixSeconds}"));
        var actual = Encoding.ASCII.GetBytes(signature.Trim().ToLowerInvariant());
        return CryptographicOperations.FixedTimeEquals(expected, actual);
    }

    private string Sign(Guid audioId, long expires) => SignPayload($"{audioId:N}.{expires}");

    // Kimlikli ses ("{id}.{expires}") ve dosya ("file:{anahtar}.{expires}") imzaları farklı önekle ayrılır
    private string SignPayload(string payload) =>
        Convert.ToHexStringLower(HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes(payload)));
}
