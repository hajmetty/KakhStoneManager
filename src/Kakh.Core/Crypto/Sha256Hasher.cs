namespace Kakh.Core.Crypto;

/// <summary>
/// سرویس هش‌گذاری SHA-256 برای رمزهای عبور و کدهای فعال‌سازی
/// </summary>
public interface ISha256Hasher
{
    /// <summary>هش رشته با salt تصادفی</summary>
    (string hash, string salt) Hash(string plain);

    /// <summary>تطابق رشته با هش</summary>
    bool Verify(string plain, string hash, string salt);

    /// <summary>هش ثابت بدون salt (برای کدهای فعال‌سازی)</summary>
    string HashFixed(string plain);
}

public class Sha256Hasher : ISha256Hasher
{
    private const int SaltSize = 16; // 128 بیت

    public (string hash, string salt) Hash(string plain)
    {
        if (string.IsNullOrEmpty(plain))
            throw new ArgumentNullException(nameof(plain));

        var saltBytes = RandomNumberGenerator.GetBytes(SaltSize);
        var hashBytes = ComputeHash(plain, saltBytes);

        return (Convert.ToBase64String(hashBytes), Convert.ToBase64String(saltBytes));
    }

    public bool Verify(string plain, string hash, string salt)
    {
        if (string.IsNullOrEmpty(plain) || string.IsNullOrEmpty(hash) || string.IsNullOrEmpty(salt))
            return false;

        try
        {
            var saltBytes = Convert.FromBase64String(salt);
            var expectedHash = Convert.FromBase64String(hash);
            var actualHash = ComputeHash(plain, saltBytes);

            return CryptographicOperations.FixedTimeEquals(expectedHash, actualHash);
        }
        catch
        {
            return false;
        }
    }

    public string HashFixed(string plain)
    {
        if (string.IsNullOrEmpty(plain))
            throw new ArgumentNullException(nameof(plain));

        var hashBytes = ComputeHash(plain, Array.Empty<byte>());
        return Convert.ToBase64String(hashBytes);
    }

    private static byte[] ComputeHash(string plain, byte[] salt)
    {
        var plainBytes = System.Text.Encoding.UTF8.GetBytes(plain);
        var combined = new byte[salt.Length + plainBytes.Length];
        Buffer.BlockCopy(salt, 0, combined, 0, salt.Length);
        Buffer.BlockCopy(plainBytes, 0, combined, salt.Length, plainBytes.Length);

        using var sha256 = SHA256.Create();
        return sha256.ComputeHash(combined);
    }
}
